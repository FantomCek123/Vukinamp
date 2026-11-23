using VukinamP.Core.Paths;

namespace VukinamP.Infrastructure.Paths;

/// <summary>
/// Putanje podataka programa. Prenosivi režim: pored programa postoji <see cref="PortableMarkerFileName"/>,
/// pa su podešavanja, sesija, plejliste, keš, alati i logovi u folderu programa (radi i sa USB-a).
/// Inače su u <c>%LOCALAPPDATA%\VukinamP</c>.
/// </summary>
/// <remarks>
/// Program se ranije zvao VuknamP: stari marker prenosivog režima i dalje važi, a stari folder podataka se pri
/// pokretanju preimenuje u novi (<see cref="MoveLegacyDataFolder"/>).
/// </remarks>
public sealed class AppPaths : IAppPaths
{
    public const string PortableMarkerFileName = "VukinamP.portable";
    public const string AppFolderName = "VukinamP";

    /// <summary>Marker prenosivog režima iz vremena kad se program zvao VuknamP.</summary>
    public const string LegacyPortableMarkerFileName = "VuknamP.portable";

    /// <summary>Folder podataka iz vremena kad se program zvao VuknamP.</summary>
    public const string LegacyAppFolderName = "VuknamP";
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
    /// <remarks>Pre izbora putanja stari folder podataka (VuknamP) se preimenuje u novi, ako novog još nema.</remarks>
    public static AppPaths ForCurrentProcess()
    {
        var localApplicationData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!IsPortableDirectory(Path.GetFullPath(AppContext.BaseDirectory)))
        {
            MoveLegacyDataFolder(localApplicationData);
        }

        return Resolve(AppContext.BaseDirectory, localApplicationData);
    }

    /// <summary>
    /// Preimenuje <c>%LOCALAPPDATA%\VuknamP</c> u <c>%LOCALAPPDATA%\VukinamP</c> kad stari postoji, a novi ne.
    /// Ako ne uspe (npr. stara verzija programa još radi i drži fajlove), stari folder ostaje i <see cref="Resolve"/>
    /// ga koristi, pa se podešavanja ne gube; sledeće pokretanje pokušava ponovo.
    /// </summary>
    /// <returns>Da li je folder preimenovan.</returns>
    public static bool MoveLegacyDataFolder(string localApplicationDataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localApplicationDataDirectory);

        var local = Path.GetFullPath(localApplicationDataDirectory);
        var legacy = Path.Combine(local, LegacyAppFolderName);
        var current = Path.Combine(local, AppFolderName);
        if (!Directory.Exists(legacy) || Directory.Exists(current))
        {
            return false;
        }

        try
        {
            Directory.Move(legacy, current);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Bira režim: prenosivi ako u <paramref name="applicationDirectory"/> postoji fajl <see cref="PortableMarkerFileName"/>
    /// (ili stari <see cref="LegacyPortableMarkerFileName"/>). Inače <c>%LOCALAPPDATA%\VukinamP</c>, osim kad njega nema,
    /// a stari <c>%LOCALAPPDATA%\VuknamP</c> postoji (nije uspelo preimenovanje): tada stari.
    /// </summary>
    /// <param name="applicationDirectory">Folder u kome je program.</param>
    /// <param name="localApplicationDataDirectory">Folder lokalnih podataka korisnika (<c>%LOCALAPPDATA%</c>).</param>
    public static AppPaths Resolve(string applicationDirectory, string localApplicationDataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(localApplicationDataDirectory);

        var applicationFullPath = Path.GetFullPath(applicationDirectory);
        var isPortable = IsPortableDirectory(applicationFullPath);

        return new AppPaths(isPortable ? applicationFullPath : LocalRoot(Path.GetFullPath(localApplicationDataDirectory)), isPortable);
    }

    private static bool IsPortableDirectory(string applicationFullPath) =>
        File.Exists(Path.Combine(applicationFullPath, PortableMarkerFileName))
        || File.Exists(Path.Combine(applicationFullPath, LegacyPortableMarkerFileName));

    private static string LocalRoot(string localApplicationDataFullPath)
    {
        var current = Path.Combine(localApplicationDataFullPath, AppFolderName);
        var legacy = Path.Combine(localApplicationDataFullPath, LegacyAppFolderName);
        return !Directory.Exists(current) && Directory.Exists(legacy) ? legacy : current;
    }
}
