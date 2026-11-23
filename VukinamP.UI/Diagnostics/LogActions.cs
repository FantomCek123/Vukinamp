using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;
using VukinamP.Core.Paths;
using VukinamP.Infrastructure.Diagnostics;
using VukinamP.UI.Errors;

namespace VukinamP.UI.Diagnostics;

/// <summary>
/// "Save log…" i "Open log folder" (glavni meni i Preferences): dijagnostika u jedan ZIP za prijavu problema
/// (<see cref="DiagnosticsExporter"/>) i folder logova u Exploreru.
/// </summary>
public sealed partial class LogActions
{
    private const string ExplorerProgram = "explorer.exe";
    private const string ZipFilter = "ZIP archive (*.zip)|*.zip";
    private const string ZipExtension = "zip";
    private const string SaveTitle = "Save log";
    private const string SavedText = "Log saved";

    private static readonly CompositeFormat SelectArgumentFormat = CompositeFormat.Parse("/select,\"{0}\"");
    private static readonly CompositeFormat SaveFailedFormat = CompositeFormat.Parse("The log could not be saved to \"{0}\": {1}");
    private static readonly CompositeFormat OpenFailedFormat = CompositeFormat.Parse("The log folder \"{0}\" could not be opened: {1}");

    private readonly IAppPaths _paths;
    private readonly string _version;
    private readonly Action _flushLog;
    private readonly ILogger _logger;

    /// <param name="version">Verzija programa za opis u ZIP-u.</param>
    /// <param name="flushLog">Spušta log na disk pre čitanja, da u ZIP uđu i poslednji redovi.</param>
    public LogActions(IAppPaths paths, string version, Action flushLog, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(flushLog);
        ArgumentNullException.ThrowIfNull(logger);

        _paths = paths;
        _version = version;
        _flushLog = flushLog;
        _logger = logger;
    }

    /// <summary>Opis sistema i programa, na vrhu <c>diagnostics.txt</c> (isti podaci kao prvi red loga).</summary>
    public static IReadOnlyList<string> DescribeSystem(IAppPaths paths, string version, DateTimeOffset now) =>
    [
        "VukinamP " + version,
        "Saved: " + now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
        "Windows: " + Environment.OSVersion.VersionString,
        ".NET: " + RuntimeInformation.FrameworkDescription,
        "Architecture: " + RuntimeInformation.ProcessArchitecture.ToString(),
        "Portable mode: " + (paths.IsPortable ? "yes" : "no"),
        "Data folder: " + paths.RootDirectory,
        "Program: " + (Environment.ProcessPath ?? string.Empty),
    ];

    /// <summary>Predlog imena ZIP-a (vreme čuvanja u imenu, pa se uzastopna čuvanja ne gaze).</summary>
    public static string SuggestFileName(DateTime now) =>
        "VukinamP-log-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "." + ZipExtension;

    /// <summary>
    /// Pita gde da sačuva ZIP, sačuva ga i otvori Explorer sa izabranim fajlom; <paramref name="notify"/> dobija kratko
    /// obaveštenje. Greška ide u log i u poruku korisniku.
    /// </summary>
    public void SaveLog(IWin32Window? owner, Action<string> notify)
    {
        ArgumentNullException.ThrowIfNull(notify);

        using var dialog = new SaveFileDialog
        {
            Title = SaveTitle,
            Filter = ZipFilter,
            DefaultExt = ZipExtension,
            AddExtension = true,
            OverwritePrompt = true,
            FileName = SuggestFileName(DateTime.Now),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };
        if (dialog.ShowDialog(owner) != DialogResult.OK)
        {
            return;
        }

        var path = dialog.FileName;
        try
        {
            _flushLog();
            var count = DiagnosticsExporter.Export(_paths, path, DescribeSystem(_paths, _version, DateTimeOffset.Now));
            LogSaved(_logger, path, count);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogSaveFailed(_logger, path, exception);
            UserMessages.ShowError(owner, string.Format(CultureInfo.CurrentCulture, SaveFailedFormat, path, exception.Message));
            return;
        }

        notify(SavedText);
        StartExplorer(owner, string.Format(CultureInfo.InvariantCulture, SelectArgumentFormat, path), path);
    }

    /// <summary>Otvara folder logova u Exploreru (pravi ga ako još ne postoji).</summary>
    public void OpenLogFolder(IWin32Window? owner)
    {
        var folder = _paths.LogsDirectory;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            UserMessages.ShowError(owner, string.Format(CultureInfo.CurrentCulture, OpenFailedFormat, folder, exception.Message));
            return;
        }

        StartExplorer(owner, "\"" + folder + "\"", folder);
    }

    private static void StartExplorer(IWin32Window? owner, string arguments, string path)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(ExplorerProgram, arguments) { UseShellExecute = true });
        }
        catch (Win32Exception exception)
        {
            UserMessages.ShowError(owner, string.Format(CultureInfo.CurrentCulture, OpenFailedFormat, path, exception.Message));
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Dijagnostika sačuvana u {Path} ({Count} fajlova).")]
    private static partial void LogSaved(ILogger logger, string path, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Dijagnostika nije sačuvana u {Path}.")]
    private static partial void LogSaveFailed(ILogger logger, string path, Exception exception);
}
