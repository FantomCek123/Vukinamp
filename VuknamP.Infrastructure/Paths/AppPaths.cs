using VuknamP.Core.Paths;

namespace VuknamP.Infrastructure.Paths;

/// <summary>
/// Putanje podataka programa. Prenosivi režim: pored programa postoji <see cref="PortableMarkerFileName"/>,
/// pa su podešavanja, sesija, plejliste, keš, alati i logovi u folderu programa (radi i sa USB-a).
/// Inače su u <c>%LOCALAPPDATA%\VuknamP</c>.
/// </summary>
public sealed class AppPaths : IAppPaths
{
    public const string PortableMarkerFileName = "VuknamP.portable";
    public const string AppFolderName = "VuknamP";
    public const string SettingsFileName = "settings.json";
    public const string SessionFileName = "session.json";
    public const string LoudnessCacheFileName = "loudness.json";
    public const string SearchIndexFileName = "search-index.bin";
    public const string PlaylistsFolderName = "playlists";
    public const string CacheFolderName = "cache";
    public const string ToolsFolderName = "tools";
    public const string LogsFolderName = "logs";
    public const string SubtitlesFolderName = "subtitles";

    private AppPaths(string rootDirectory, bool isPortable)
    {
        RootDirectory = rootDirectory;
        IsPortable = isPortable;
        SettingsFile = Path.Combine(rootDirectory, SettingsFileName);
        SessionFile = Path.Combine(rootDirectory, SessionFileName);
        LoudnessCacheFile = Path.Combine(rootDirectory, LoudnessCacheFileName);
        SearchIndexFile = Path.Combine(rootDirectory, SearchIndexFileName);
        PlaylistsDirectory = Path.Combine(rootDirectory, PlaylistsFolderName);
        CacheDirectory = Path.Combine(rootDirectory, CacheFolderName);
        ToolsDirectory = Path.Combine(rootDirectory, ToolsFolderName);
        LogsDirectory = Path.Combine(rootDirectory, LogsFolderName);
        SubtitlesDirectory = Path.Combine(rootDirectory, SubtitlesFolderName);
    }

    public bool IsPortable { get; }

    public string RootDirectory { get; }

    public string SettingsFile { get; }

    public string SessionFile { get; }

    public string LoudnessCacheFile { get; }

    public string SearchIndexFile { get; }

    public string PlaylistsDirectory { get; }

    public string CacheDirectory { get; }

    public string ToolsDirectory { get; }

    public string LogsDirectory { get; }

    /// <summary>Skinuti titlovi za video u čiji folder ne može da se piše.</summary>
    public string SubtitlesDirectory { get; }

    /// <summary>Putanje za program koji se trenutno izvršava (folder programa i lokalni podaci korisnika).</summary>
    public static AppPaths ForCurrentProcess() =>
        Resolve(AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// <summary>Bira režim: prenosivi ako u <paramref name="applicationDirectory"/> postoji fajl <see cref="PortableMarkerFileName"/>.</summary>
    /// <param name="applicationDirectory">Folder u kome je program.</param>
    /// <param name="localApplicationDataDirectory">Folder lokalnih podataka korisnika (<c>%LOCALAPPDATA%</c>).</param>
    public static AppPaths Resolve(string applicationDirectory, string localApplicationDataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(localApplicationDataDirectory);

        var applicationFullPath = Path.GetFullPath(applicationDirectory);
        var isPortable = File.Exists(Path.Combine(applicationFullPath, PortableMarkerFileName));

        var root = isPortable
            ? applicationFullPath
            : Path.Combine(Path.GetFullPath(localApplicationDataDirectory), AppFolderName);

        return new AppPaths(root, isPortable);
    }
}
