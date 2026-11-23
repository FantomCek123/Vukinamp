using System.Buffers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Files;

namespace VukinamP.Infrastructure.Settings;

/// <summary>
/// Čuva podešavanja u JSON fajlu (UTF-8, uvučen): <c>{ "version": 1, "values": { "ključ": vrednost } }</c>.
/// Upis je atomski sa rezervnom kopijom (<see cref="AtomicFileWriter"/>), kao kod sesije.
/// </summary>
/// <remarks>
/// <para>
/// Oblik svake vrednosti određuje njena definicija iz <see cref="SettingsCatalog"/> (<see cref="ISettingDefinition.TryReadJson"/>
/// i <see cref="ISettingDefinition.WriteJson"/>), pa nova vrsta podešavanja ne menja store. Fajl je namenjen i ručnom
/// uređivanju: čitanje dozvoljava komentare i zareze na kraju, i BOM.
/// </para>
/// <para>
/// Čitanje je tolerantno: vrednost pogrešnog oblika, van opsega ili sa nepoznatim ključem se preskače i prijavljuje
/// (<see cref="SettingsLoadResult.Issues"/> i log), a to podešavanje ostaje podrazumevano. Glavni fajl koji nedostaje
/// ili je oštećen zamenjuje rezervna kopija, pa prazan skup vrednosti. Noviji format se čita koliko je poznat.
/// </para>
/// <para>
/// Upis piše sva podešavanja iz kataloga, i ona na podrazumevanoj vrednosti: fajl je tako potpun i lak za ručnu izmenu.
/// Nepoznati ključevi se ne čuvaju.
/// </para>
/// </remarks>
public sealed partial class JsonSettingsStore : ISettingsStore, IDisposable
{
    public const int FormatVersion = 1;

    private const string VersionPropertyName = "version";
    private const string ValuesPropertyName = "values";

    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly JsonWriterOptions WriteOptions = new() { Indented = true };

    private readonly SettingsCatalog _catalog;
    private readonly ILogger _logger;
    private readonly AtomicFileWriter _file;

    /// <param name="filePath">Puna putanja fajla podešavanja (dobija se od <c>IAppPaths</c>).</param>
    /// <param name="catalog">Definicije koje određuju koji ključevi postoje i kako se čitaju i pišu.</param>
    /// <param name="logger">Log za oporavak i preskočene vrednosti.</param>
    public JsonSettingsStore(string filePath, SettingsCatalog catalog, ILogger<JsonSettingsStore>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        _catalog = catalog;
        _logger = logger ?? NullLogger<JsonSettingsStore>.Instance;
        _file = new AtomicFileWriter(filePath, _logger);
    }

    public string FilePath => _file.FilePath;

    /// <summary>Prethodni uspešan upis; koristi se kad je glavni fajl oštećen.</summary>
    public string BackupPath => _file.BackupPath;

    /// <summary>Privremeni fajl u koji se piše pre zamene.</summary>
    public string TempPath => _file.TempPath;

    public async Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        var issues = new List<string>();

        var result =
            await TryLoadAsync(FilePath, SettingsLoadSource.Main, issues, cancellationToken).ConfigureAwait(false)
            ?? await TryLoadAsync(BackupPath, SettingsLoadSource.Backup, issues, cancellationToken).ConfigureAwait(false)
            ?? new SettingsLoadResult(new Dictionary<string, object>(), SettingsLoadSource.Initial, issues);

        foreach (var issue in result.Issues)
        {
            LogLoadIssue(_logger, issue);
        }

        return result;
    }

    public async Task SaveAsync(IReadOnlyDictionary<string, object> values, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);

        var content = Serialize(values);
        await _file.WriteAsync(content, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose() => _file.Dispose();

    private byte[] Serialize(IReadOnlyDictionary<string, object> values)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriteOptions))
        {
            writer.WriteStartObject();
            writer.WriteNumber(VersionPropertyName, FormatVersion);
            writer.WriteStartObject(ValuesPropertyName);

            // Po redosledu kataloga, da fajl bude uredan i da se ne menja bez potrebe.
            foreach (var definition in _catalog.Definitions)
            {
                if (values.TryGetValue(definition.Key, out var value))
                {
                    writer.WritePropertyName(definition.Key);
                    definition.WriteJson(writer, value);
                }
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    private async Task<SettingsLoadResult?> TryLoadAsync(
        string path,
        SettingsLoadSource source,
        List<string> issues,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            if (source == SettingsLoadSource.Main && File.Exists(BackupPath))
            {
                issues.Add($"Fajl podešavanja '{path}' ne postoji; pokušava se rezervna kopija.");
            }

            return null;
        }

        try
        {
            var content = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            var memory = content.AsMemory();
            if (memory.Span.StartsWith(Utf8Bom))
            {
                memory = memory[Utf8Bom.Length..];
            }

            using var document = JsonDocument.Parse(memory, ReadOptions);
            var values = ReadValues(document.RootElement, issues);
            return new SettingsLoadResult(values, source, issues);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException
                                              or InvalidOperationException)
        {
            issues.Add($"Fajl podešavanja '{path}' ne može da se pročita: {exception.Message}");
            return null;
        }
    }

    // Baca JsonException kad ceo fajl nema očekivan oblik; neispravne pojedinačne vrednosti samo preskače.
    private Dictionary<string, object> ReadValues(JsonElement root, List<string> issues)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Koren fajla podešavanja mora biti objekat.");
        }

        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        if (!root.TryGetProperty(ValuesPropertyName, out var valuesElement))
        {
            return values;
        }

        if (valuesElement.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException($"Polje '{ValuesPropertyName}' mora biti objekat.");
        }

        foreach (var property in valuesElement.EnumerateObject())
        {
            if (!_catalog.TryGet(property.Name, out var definition))
            {
                issues.Add($"Nepoznato podešavanje '{property.Name}' se preskače.");
                continue;
            }

            if (!definition.TryReadJson(property.Value, out var value) || value is null)
            {
                issues.Add($"Podešavanje '{property.Name}' ima neispravan oblik vrednosti; koristi se podrazumevana.");
                continue;
            }

            var validation = definition.ValidateValue(value);
            if (!validation.IsValid)
            {
                issues.Add($"Podešavanje '{property.Name}' ima neispravnu vrednost ({validation.Error}); koristi se podrazumevana.");
                continue;
            }

            // Poslednja vrednost pobeđuje ako se ključ ponavlja.
            values[property.Name] = value;
        }

        return values;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Učitavanje podešavanja: {Issue}")]
    private static partial void LogLoadIssue(ILogger logger, string issue);
}
