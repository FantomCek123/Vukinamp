using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace VukinamP.Infrastructure.Files;

/// <summary>
/// Atomski upis fajla sa rezervnom kopijom prethodnog upisa. Sadržaj se upiše u privremeni fajl (<see cref="TempPath"/>)
/// i spusti na disk, pa se jednom operacijom zameni sa glavnim, a dotadašnji glavni postaje rezervna kopija
/// (<see cref="BackupPath"/>). Pad usred upisa zato ostavlja ili staro ili novo stanje, nikad prepolovljen fajl.
/// Upisi se ne preklapaju, pa se isti objekat deli između periodičnog čuvanja i čuvanja pri izlasku.
/// </summary>
public sealed partial class AtomicFileWriter : IDisposable
{
    public const string BackupSuffix = ".bak";
    public const string TempSuffix = ".tmp";

    private const int WriteBufferSize = 4096;

    private readonly ILogger _logger;
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    /// <param name="filePath">Puna putanja glavnog fajla.</param>
    /// <param name="logger">Log za slučaj kad zamena fajla nije podržana.</param>
    public AtomicFileWriter(string filePath, ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!Path.IsPathFullyQualified(filePath))
        {
            throw new ArgumentException($"Putanja '{filePath}' nije puna.", nameof(filePath));
        }

        FilePath = Path.GetFullPath(filePath);
        BackupPath = FilePath + BackupSuffix;
        TempPath = FilePath + TempSuffix;
        _logger = logger ?? NullLogger.Instance;
    }

    public string FilePath { get; }

    /// <summary>Prethodni uspešan upis; koristi se kad je glavni fajl oštećen.</summary>
    public string BackupPath { get; }

    /// <summary>Privremeni fajl u koji se piše pre zamene.</summary>
    public string TempPath { get; }

    public async Task WriteAsync(byte[] content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Path.GetDirectoryName(FilePath) is { } directory)
            {
                Directory.CreateDirectory(directory);
            }

            await WriteTempFileAsync(content, cancellationToken).ConfigureAwait(false);
            ReplaceMainFile();
        }
        finally
        {
            _writeGate.Release();
        }
    }

    public void Dispose() => _writeGate.Dispose();

    private async Task WriteTempFileAsync(byte[] content, CancellationToken cancellationToken)
    {
        var stream = new FileStream(
            TempPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            WriteBufferSize,
            FileOptions.Asynchronous | FileOptions.WriteThrough);

        await using (stream.ConfigureAwait(false))
        {
            await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);

            // Sadržaj mora biti na disku pre zamene; inače bi posle nestanka struje glavni fajl mogao biti prazan.
            stream.Flush(flushToDisk: true);
        }
    }

    private void ReplaceMainFile()
    {
        if (!File.Exists(FilePath))
        {
            File.Move(TempPath, FilePath);
            return;
        }

        try
        {
            // Jedna operacija sistema: privremeni postaje glavni, a stari glavni rezervna kopija.
            File.Replace(TempPath, FilePath, BackupPath, ignoreMetadataErrors: true);
        }
        catch (Exception exception) when (exception is IOException or PlatformNotSupportedException)
        {
            // Neki fajl sistemi (mrežni diskovi) ne podržavaju zamenu; tada kopija pa premeštanje sa prepisivanjem.
            LogReplaceFallback(_logger, FilePath, exception);
            File.Copy(FilePath, BackupPath, overwrite: true);
            File.Move(TempPath, FilePath, overwrite: true);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Zamena fajla '{Path}' nije podržana; koristi se kopiranje.")]
    private static partial void LogReplaceFallback(ILogger logger, string path, Exception exception);
}
