using System.Text.Json;
using Microsoft.Extensions.Logging;
using VukinamP.Core.Loudness;
using VukinamP.Infrastructure.Files;
using VukinamP.Infrastructure.Loudness.Json;

namespace VukinamP.Infrastructure.Loudness;

/// <summary>
/// Čuva keš glasnoće u JSON fajlu (UTF-8), sa atomskim upisom i rezervnom kopijom (<see cref="AtomicFileWriter"/>).
/// </summary>
/// <remarks>
/// Čitanje: glavni fajl, pa rezervna kopija, pa prazan keš; dozvoljeni su BOM, komentari i zarezi na kraju. Neispravan unos (relativna putanja, negativna veličina,
/// glasnoća ili vrh van opsega) se preskače i prijavljuje u log; ostali se čitaju. Noviji format se čita koliko je
/// poznat. Keš je samo ubrzanje: najgore što oštećen fajl napravi je ponovno merenje.
/// </remarks>
internal sealed partial class LoudnessCacheStore : IDisposable
{
    public const int CurrentVersion = 1;

    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    private readonly AtomicFileWriter _file;
    private readonly ILogger _logger;

    public LoudnessCacheStore(string filePath, ILogger logger)
    {
        _logger = logger;
        _file = new AtomicFileWriter(filePath, logger);
    }

    public string FilePath => _file.FilePath;

    public async Task<IReadOnlyList<LoudnessCacheEntry>> LoadAsync(CancellationToken cancellationToken)
    {
        return await TryLoadAsync(_file.FilePath, cancellationToken).ConfigureAwait(false)
            ?? await TryLoadAsync(_file.BackupPath, cancellationToken).ConfigureAwait(false)
            ?? [];
    }

    public async Task SaveAsync(IReadOnlyCollection<LoudnessCacheEntry> entries, CancellationToken cancellationToken)
    {
        var document = new LoudnessCacheDocument
        {
            Version = CurrentVersion,
            Entries = [.. entries.Select(ToDocument)],
        };

        var content = JsonSerializer.SerializeToUtf8Bytes(document, LoudnessCacheJsonContext.Default.LoudnessCacheDocument);
        await _file.WriteAsync(content, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose() => _file.Dispose();

    private static LoudnessEntryDocument ToDocument(LoudnessCacheEntry entry) => new()
    {
        Path = entry.Path,
        Size = entry.Identity.Size,
        Modified = entry.Identity.LastWriteTimeUtc,
        LastUsed = entry.LastUsed,
        Loudness = entry.Loudness.IntegratedLoudness,
        Peak = entry.Loudness.SamplePeak,
    };

    private static LoudnessCacheEntry? FromDocument(LoudnessEntryDocument? document)
    {
        if (document is not { Path: { } path } || !Path.IsPathFullyQualified(path) || document.Size < 0)
        {
            return null;
        }

        if (document.Loudness is { } loudness && !double.IsFinite(loudness))
        {
            return null;
        }

        if (!double.IsFinite(document.Peak) || document.Peak < 0)
        {
            return null;
        }

        return new LoudnessCacheEntry(
            path,
            new FileIdentity(document.Size, DateTime.SpecifyKind(document.Modified.ToUniversalTime(), DateTimeKind.Utc)),
            new TrackLoudness(document.Loudness, document.Peak),
            document.LastUsed);
    }

    private async Task<List<LoudnessCacheEntry>?> TryLoadAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            ReadOnlyMemory<byte> content = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            if (content.Span.StartsWith(Utf8Bom))
            {
                content = content[Utf8Bom.Length..];
            }

            var document = JsonSerializer.Deserialize(content.Span, LoudnessCacheJsonContext.Default.LoudnessCacheDocument)
                ?? throw new JsonException("Fajl keša glasnoće je prazan (null).");

            var entries = new List<LoudnessCacheEntry>();
            var skipped = 0;

            foreach (var item in document.Entries ?? [])
            {
                if (FromDocument(item) is { } entry)
                {
                    entries.Add(entry);
                }
                else
                {
                    skipped++;
                }
            }

            if (skipped > 0)
            {
                LogEntriesSkipped(_logger, path, skipped);
            }

            return entries;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException
                                              or NotSupportedException)
        {
            LogLoadFailed(_logger, path, exception);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Keš glasnoće '{Path}' ne može da se pročita.")]
    private static partial void LogLoadFailed(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Keš glasnoće '{Path}': preskočeno {Count} neispravnih unosa.")]
    private static partial void LogEntriesSkipped(ILogger logger, string path, int count);
}
