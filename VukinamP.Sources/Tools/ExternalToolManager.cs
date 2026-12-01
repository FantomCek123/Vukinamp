using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Sources.Processes;

namespace VukinamP.Sources.Tools;

/// <summary>
/// Obezbeđuje spoljne alate u folderu alata (<c>IAppPaths.ToolsDirectory</c>): ako alat postoji i njegova verzija nije
/// starija od najmanje, koristi se; inače se preuzima poslednje izdanje, proverava SHA-256 suma iz istog izdanja,
/// raspakuje (Deno je u ZIP-u) i tek tada stavlja pod pravo ime, pa prekid nikad ne ostavi pokvaren alat. Provera
/// verzije se radi jednom po pokretanju programa (dok je ne poništi <see cref="Invalidate"/>, npr. posle ažuriranja).
/// Istovremeni zahtevi za isti alat dele jednu pripremu; neuspela priprema se ne pamti, pa sledeći zahtev pokušava
/// ponovo. Alati se preuzimaju tek kad zatrebaju, pa korisnik koji ne koristi YouTube (ni fajlove koje Windows ne ume
/// da dekoduje) nikad ništa ne preuzima. Alat sa DLL-ovima (FFmpeg) se raspakuje ceo u svoj podfolder, koji se
/// zamenjuje odjednom.
/// </summary>
public sealed partial class ExternalToolManager : IDisposable
{
    /// <summary>
    /// Najduže čekanje na <c>--version</c>. yt-dlp je raspakujući program (PyInstaller), pa prvo pokretanje na
    /// slabom računaru, uz proveru antivirusa, ume da traje.
    /// </summary>
    public static readonly TimeSpan VersionCheckTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Najveći program koji se prihvata iz arhive (Deno ima oko 110 MB, FFmpeg-ov avcodec oko 95 MB).</summary>
    public const long MaxExtractedSize = 1024L * 1024 * 1024;

    /// <summary>Podfolder za preuzimanje u toku; program se odatle samo premešta.</summary>
    public const string DownloadFolderName = "download";

    private const string ChecksumSuffix = ".sha256";
    private const string StagingSuffix = ".new";

    private readonly IProcessRunner _runner;
    private readonly IFileDownloader _downloader;
    private readonly ILogger _logger;
    private readonly Dictionary<string, Task<string>> _preparations = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _shutdown = new();

    public ExternalToolManager(string toolsDirectory, IProcessRunner runner, IFileDownloader downloader, ILogger<ExternalToolManager>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolsDirectory);
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(downloader);

        if (!Path.IsPathFullyQualified(toolsDirectory))
        {
            throw new ArgumentException("Folder alata mora biti puna putanja.", nameof(toolsDirectory));
        }

        ToolsDirectory = toolsDirectory;
        _runner = runner;
        _downloader = downloader;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// Preuzimanje alata je počelo (prvi put, ili posle zamene stare verzije). Stiže sa pozadinske niti; UI tako može da
    /// javi zašto pesma kasni.
    /// </summary>
    public event EventHandler<ExternalToolEventArgs>? DownloadStarted;

    /// <summary>Alat nije mogao da se pripremi (preuzimanje ili provera nije uspela). Stiže sa pozadinske niti.</summary>
    public event EventHandler<ExternalToolEventArgs>? PreparationFailed;

    /// <summary>Folder alata.</summary>
    public string ToolsDirectory { get; }

    /// <summary>Gde alat stoji kad je instaliran.</summary>
    public string GetPath(ExternalToolDefinition tool)
    {
        ArgumentNullException.ThrowIfNull(tool);

        return tool.InstallDirectory is null
            ? Path.Combine(ToolsDirectory, tool.FileName)
            : Path.Combine(ToolsDirectory, tool.InstallDirectory, tool.FileName);
    }

    /// <summary>
    /// Vraća putanju alata koji radi, a po potrebi ga preuzima. Neuspeh je <see cref="ToolInstallException"/>.
    /// Prekid pozivaoca prekida samo njegovo čekanje; započeta priprema se završava za ostale.
    /// </summary>
    public Task<string> EnsureInstalledAsync(ExternalToolDefinition tool, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tool);
        ObjectDisposedException.ThrowIf(_shutdown.IsCancellationRequested, this);

        Task<string> preparation;
        lock (_lock)
        {
            if (!_preparations.TryGetValue(tool.FileName, out preparation!) || preparation.IsFaulted || preparation.IsCanceled)
            {
                preparation = Task.Run(() => PrepareAsync(tool, _shutdown.Token));
                _preparations[tool.FileName] = preparation;
            }
        }

        return preparation.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Zaboravlja da je alat proveren, pa sledeći <see cref="EnsureInstalledAsync"/> ponovo proverava verziju (i po
    /// potrebi preuzima). Poziva se posle ažuriranja alata; priprema u toku se ne dira.
    /// </summary>
    public void Invalidate(ExternalToolDefinition tool)
    {
        ArgumentNullException.ThrowIfNull(tool);

        lock (_lock)
        {
            if (_preparations.TryGetValue(tool.FileName, out var preparation) && preparation.IsCompleted)
            {
                _preparations.Remove(tool.FileName);
            }
        }
    }

    /// <summary>Verzija alata na putanji, ili null ako ne može da se pokrene ili ne ispiše verziju.</summary>
    public async Task<Version?> GetVersionAsync(ExternalToolDefinition tool, string path, CancellationToken cancellationToken = default)
    {
        var output = await RunVersionAsync(tool, path, cancellationToken).ConfigureAwait(false);
        return output is null ? null : ToolVersionParser.Parse(output);
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
    }

    // Izlaz provere verzije, ili null kad program ne može da se pokrene ili ne uspe.
    private async Task<string?> RunVersionAsync(ExternalToolDefinition tool, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tool);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        ProcessRunResult result;
        try
        {
            result = await _runner.RunAsync(
                new ProcessRunRequest(path, tool.VersionArguments) { Timeout = VersionCheckTimeout, WorkingDirectory = ToolsDirectory },
                cancellationToken).ConfigureAwait(false);
        }
        catch (ProcessStartException exception)
        {
            LogVersionCheckFailed(_logger, tool.Name, exception.Message);
            return null;
        }

        if (!result.Succeeded)
        {
            LogVersionCheckFailed(_logger, tool.Name, result.TimedOut ? "isteklo vreme" : $"izlazni kod {result.ExitCode}: {result.StandardError.Trim()}");
            return null;
        }

        return result.StandardOutput;
    }

    // Da li alat na putanji radi: pokreće se, a kad je zadata najmanja verzija, nije stariji od nje. Uz to i opis
    // verzije za log (broj, ili prvi red izlaza kod alata bez broja verzije).
    private async Task<(bool IsUsable, string Version)> CheckAsync(ExternalToolDefinition tool, string path, CancellationToken cancellationToken)
    {
        var output = await RunVersionAsync(tool, path, cancellationToken).ConfigureAwait(false);
        if (output is null)
        {
            return (false, "ne pokreće se");
        }

        if (tool.MinimumVersion is null)
        {
            return (true, FirstLine(output));
        }

        var version = ToolVersionParser.Parse(output);
        return (version is not null && version >= tool.MinimumVersion, version?.ToString() ?? "nepoznata verzija");
    }

    private static string FirstLine(string output)
    {
        var text = output.AsSpan().Trim();
        var end = text.IndexOfAny('\r', '\n');
        return (end < 0 ? text : text[..end]).ToString();
    }

    private async Task<string> PrepareAsync(ExternalToolDefinition tool, CancellationToken cancellationToken)
    {
        var path = GetPath(tool);
        try
        {
            if (File.Exists(path))
            {
                var current = await CheckAsync(tool, path, cancellationToken).ConfigureAwait(false);
                if (current.IsUsable)
                {
                    LogReady(_logger, tool.Name, current.Version);
                    return path;
                }

                var required = tool.MinimumVersion is { } minimum ? minimum.ToString() : "program koji se pokreće";
                LogReplacing(_logger, tool.Name, current.Version, required);
            }

            DownloadStarted?.Invoke(this, new ExternalToolEventArgs(tool.Name));
            await InstallAsync(tool, path, cancellationToken).ConfigureAwait(false);

            var installed = await CheckAsync(tool, path, cancellationToken).ConfigureAwait(false);
            if (!installed.IsUsable)
            {
                DeleteInstalledQuietly(tool, path);
                throw new ToolInstallException(tool.MinimumVersion is null
                    ? $"Preuzeti {tool.Name} ne može da se pokrene."
                    : $"Preuzeti {tool.Name} ima verziju {installed.Version}, a potrebna je bar {tool.MinimumVersion}.");
            }

            LogInstalled(_logger, tool.Name, installed.Version);
            return path;
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or UnauthorizedAccessException or InvalidDataException)
        {
            LogInstallFailed(_logger, tool.Name, exception);
            PreparationFailed?.Invoke(this, new ExternalToolEventArgs(tool.Name));
            throw new ToolInstallException($"{tool.Name} nije mogao da se preuzme: {exception.Message}", exception);
        }
        catch (ToolInstallException exception)
        {
            LogInstallFailed(_logger, tool.Name, exception);
            PreparationFailed?.Invoke(this, new ExternalToolEventArgs(tool.Name));
            throw;
        }
    }

    private async Task InstallAsync(ExternalToolDefinition tool, string path, CancellationToken cancellationToken)
    {
        var downloadDirectory = Path.Combine(ToolsDirectory, DownloadFolderName);
        Directory.CreateDirectory(downloadDirectory);

        var assetPath = Path.Combine(downloadDirectory, tool.AssetName);
        var checksumPath = assetPath + ChecksumSuffix;
        var programPath = tool.ArchiveEntryName is null ? assetPath : Path.Combine(downloadDirectory, tool.FileName);
        var stagingDirectory = tool.InstallDirectory is null ? null : Path.Combine(downloadDirectory, tool.InstallDirectory + StagingSuffix);

        try
        {
            LogDownloading(_logger, tool.Name, tool.DownloadUri);
            await _downloader.DownloadAsync(tool.DownloadUri, assetPath, cancellationToken).ConfigureAwait(false);
            await _downloader.DownloadAsync(tool.ChecksumUri, checksumPath, cancellationToken).ConfigureAwait(false);

            // ReadAllText prepoznaje BOM, pa radi i sa UTF-16 izlazom PowerShell-a.
            var checksums = await File.ReadAllTextAsync(checksumPath, cancellationToken).ConfigureAwait(false);
            var expected = ChecksumFile.FindSha256(checksums, tool.AssetName)
                ?? throw new ToolInstallException($"U fajlu kontrolnih suma nema sume za {tool.AssetName}.");
            var actual = await ComputeSha256Async(assetPath, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
            {
                throw new ToolInstallException($"Suma preuzetog fajla {tool.AssetName} ne odgovara objavljenoj (očekivano {expected}, dobijeno {actual}).");
            }

            if (tool.ArchiveDirectoryName is { } directoryName && stagingDirectory is not null)
            {
                await InstallDirectoryAsync(tool, directoryName, assetPath, stagingDirectory, Path.GetDirectoryName(path)!, cancellationToken).ConfigureAwait(false);
                return;
            }

            if (tool.ArchiveEntryName is { } entryName)
            {
                await ExtractAsync(assetPath, entryName, programPath, cancellationToken).ConfigureAwait(false);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Move(programPath, path, overwrite: true);
        }
        finally
        {
            DeleteQuietly(assetPath);
            DeleteQuietly(checksumPath);
            DeleteQuietly(programPath);
            if (stagingDirectory is not null)
            {
                DeleteDirectoryQuietly(stagingDirectory);
            }
        }
    }

    // Raspakuje folder iz arhive u privremeni folder, pa njime odjednom zamenjuje folder alata: nikad ne ostanu
    // pomešani fajlovi dve verzije.
    private static async Task InstallDirectoryAsync(
        ExternalToolDefinition tool,
        string directoryName,
        string archivePath,
        string stagingDirectory,
        string installDirectory,
        CancellationToken cancellationToken)
    {
        DeleteDirectoryQuietly(stagingDirectory);
        Directory.CreateDirectory(stagingDirectory);
        await ExtractDirectoryAsync(archivePath, directoryName, stagingDirectory, tool.ExcludedFileNames, cancellationToken).ConfigureAwait(false);
        if (!File.Exists(Path.Combine(stagingDirectory, tool.FileName)))
        {
            throw new ToolInstallException($"U arhivi {tool.AssetName} nema programa {tool.FileName} u folderu {directoryName}.");
        }

        if (Directory.Exists(installDirectory))
        {
            Directory.Delete(installDirectory, recursive: true);
        }

        Directory.Move(stagingDirectory, installDirectory);
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        var stream = File.OpenRead(path);
        await using (stream.ConfigureAwait(false))
        {
            var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
            return Convert.ToHexStringLower(hash);
        }
    }

    private static async Task ExtractAsync(string archivePath, string entryName, string destinationPath, CancellationToken cancellationToken)
    {
        var archive = await ZipFile.OpenReadAsync(archivePath, cancellationToken).ConfigureAwait(false);
        await using (archive.ConfigureAwait(false))
        {
            // Odredište je uvek naša putanja, pa ime iz arhive ne može da piše van foldera.
            var entry = archive.Entries.FirstOrDefault(e => string.Equals(e.Name, entryName, StringComparison.OrdinalIgnoreCase))
                ?? throw new ToolInstallException($"U arhivi {Path.GetFileName(archivePath)} nema fajla {entryName}.");

            if (entry.Length > MaxExtractedSize)
            {
                throw new ToolInstallException($"Fajl {entryName} u arhivi je prevelik ({entry.Length} B).");
            }

            await entry.ExtractToFileAsync(destinationPath, overwrite: true, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task ExtractDirectoryAsync(
        string archivePath,
        string directoryName,
        string destinationDirectory,
        IReadOnlyList<string> excludedFileNames,
        CancellationToken cancellationToken)
    {
        var archive = await ZipFile.OpenReadAsync(archivePath, cancellationToken).ConfigureAwait(false);
        await using (archive.ConfigureAwait(false))
        {
            foreach (var entry in archive.Entries)
            {
                if (!IsDirectlyIn(entry.FullName, directoryName)
                    || excludedFileNames.Contains(entry.Name, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (entry.Length > MaxExtractedSize)
                {
                    throw new ToolInstallException($"Fajl {entry.Name} u arhivi je prevelik ({entry.Length} B).");
                }

                // Odredište je samo ime fajla u našem folderu, pa ime iz arhive ne može da piše van njega.
                await entry.ExtractToFileAsync(Path.Combine(destinationDirectory, entry.Name), overwrite: true, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    // Fajl (ne folder) čiji roditeljski folder u arhivi ima zadato ime, na bilo kojoj dubini ("paket/bin/x.dll").
    private static bool IsDirectlyIn(string entryPath, string directoryName)
    {
        var segments = entryPath.Split('/', '\\');
        return segments.Length >= 2
            && segments[^1].Length > 0
            && segments[^1] is not ("." or "..")
            && string.Equals(segments[^2], directoryName, StringComparison.OrdinalIgnoreCase);
    }

    private void DeleteInstalledQuietly(ExternalToolDefinition tool, string path)
    {
        if (tool.InstallDirectory is null)
        {
            DeleteQuietly(path);
        }
        else
        {
            DeleteDirectoryQuietly(Path.Combine(ToolsDirectory, tool.InstallDirectory));
        }
    }

    private static void DeleteDirectoryQuietly(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
            // Ostatak se briše pri sledećem preuzimanju.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Ostatak se zamenjuje pri sledećem preuzimanju.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "{Tool} {Version} je spreman.")]
    private static partial void LogReady(ILogger logger, string tool, string version);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Tool} ({Version}) se zamenjuje; potreban je {Minimum}.")]
    private static partial void LogReplacing(ILogger logger, string tool, string version, string minimum);

    [LoggerMessage(Level = LogLevel.Information, Message = "Preuzima se {Tool} sa {Uri}.")]
    private static partial void LogDownloading(ILogger logger, string tool, Uri uri);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Tool} ({Version}) je preuzet i proveren.")]
    private static partial void LogInstalled(ILogger logger, string tool, string version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Tool} nije mogao da se pripremi.")]
    private static partial void LogInstallFailed(ILogger logger, string tool, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Provera verzije alata {Tool} nije uspela: {Reason}")]
    private static partial void LogVersionCheckFailed(ILogger logger, string tool, string reason);
}
