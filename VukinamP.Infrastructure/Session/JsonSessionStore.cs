using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Infrastructure.Files;
using VukinamP.Infrastructure.Session.Json;
using VukinamP.Playback.Session;

namespace VukinamP.Infrastructure.Session;

/// <summary>
/// Čuva stanje sesije u JSON fajlu (UTF-8), sa atomskim upisom i rezervnom kopijom prethodnog upisa.
/// </summary>
/// <remarks>
/// <para>
/// Upis: ceo sadržaj se prvo napravi u memoriji, upiše u privremeni fajl (<see cref="TempPath"/>) i spusti na disk,
/// pa se privremeni fajl jednom operacijom zameni sa glavnim, a dotadašnji glavni postaje rezervna kopija
/// (<see cref="BackupPath"/>). Pad usred upisa zato ostavlja ili staro ili novo stanje, nikad prepolovljen fajl.
/// </para>
/// <para>
/// Čitanje: glavni fajl; ako nedostaje ili je oštećen, rezervna kopija; ako ni ona ne valja, početno stanje.
/// Zaostali privremeni fajl (pad pre zamene) se ne čita, a sledeći upis ga prepisuje.
/// </para>
/// <para>Upisi se ne preklapaju, pa store može da se deli između periodičnog čuvanja i čuvanja pri izlasku.</para>
/// </remarks>
public sealed partial class JsonSessionStore : ISessionStore, IDisposable
{
    public const string BackupSuffix = AtomicFileWriter.BackupSuffix;
    public const string TempSuffix = AtomicFileWriter.TempSuffix;

    private readonly SessionDocumentMapper _mapper;
    private readonly ILogger _logger;
    private readonly AtomicFileWriter _file;

    /// <param name="filePath">Puna putanja fajla sesije (dobija se od <c>IAppPaths</c>).</param>
    /// <param name="codecs">Codec-i za lokacije pesama (<see cref="SessionLocationCodecs.CreateDefault"/>).</param>
    /// <param name="logger">Log za oporavak i preskočene stavke.</param>
    public JsonSessionStore(
        string filePath,
        IEnumerable<ISessionLocationCodec> codecs,
        ILogger<JsonSessionStore>? logger = null)
    {
        _logger = logger ?? NullLogger<JsonSessionStore>.Instance;
        _file = new AtomicFileWriter(filePath, _logger);
        _mapper = new SessionDocumentMapper(codecs);
    }

    public string FilePath => _file.FilePath;

    /// <summary>Prethodni uspešan upis; koristi se kad je glavni fajl oštećen.</summary>
    public string BackupPath => _file.BackupPath;

    /// <summary>Privremeni fajl u koji se piše pre zamene.</summary>
    public string TempPath => _file.TempPath;

    public async Task<SessionLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        var issues = new List<string>();

        var result =
            await TryLoadAsync(FilePath, SessionLoadSource.Main, issues, cancellationToken).ConfigureAwait(false)
            ?? await TryLoadAsync(BackupPath, SessionLoadSource.Backup, issues, cancellationToken).ConfigureAwait(false)
            ?? new SessionLoadResult(PlaybackSessionState.Initial, SessionLoadSource.Initial, issues);

        foreach (var issue in result.Issues)
        {
            LogLoadIssue(_logger, issue);
        }

        return result;
    }

    public async Task SaveAsync(PlaybackSessionState state, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);

        var issues = new List<string>();
        var document = _mapper.ToDocument(state, issues);
        var content = JsonSerializer.SerializeToUtf8Bytes(document, SessionJsonContext.Default.SessionDocument);

        foreach (var issue in issues)
        {
            LogSaveIssue(_logger, issue);
        }

        await _file.WriteAsync(content, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose() => _file.Dispose();

    private async Task<SessionLoadResult?> TryLoadAsync(
        string path,
        SessionLoadSource source,
        List<string> issues,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            if (source == SessionLoadSource.Main && File.Exists(BackupPath))
            {
                issues.Add($"Fajl sesije '{path}' ne postoji; pokušava se rezervna kopija.");
            }

            return null;
        }

        try
        {
            var content = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            var document = JsonSerializer.Deserialize(content, SessionJsonContext.Default.SessionDocument)
                ?? throw new JsonException("Fajl sesije je prazan (null).");

            var state = _mapper.FromDocument(document, issues);
            return new SessionLoadResult(state, source, issues);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException
                                              or ArgumentException or InvalidOperationException)
        {
            issues.Add($"Fajl sesije '{path}' ne može da se pročita: {exception.Message}");
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Učitavanje sesije: {Issue}")]
    private static partial void LogLoadIssue(ILogger logger, string issue);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Čuvanje sesije: {Issue}")]
    private static partial void LogSaveIssue(ILogger logger, string issue);
}
