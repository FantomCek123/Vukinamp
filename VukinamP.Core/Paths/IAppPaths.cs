namespace VukinamP.Core.Paths;

/// <summary>
/// Jedino mesto koje zna gde su podaci programa. Niko drugi ne gradi putanje.
/// U normalnom režimu podaci su u <c>%LOCALAPPDATA%\VukinamP</c>, a u prenosivom (pored programa postoji
/// <c>VukinamP.portable</c>) u folderu programa. Sve putanje su pune. Folderi se ne prave ovde:
/// ko piše, prvo napravi folder.
/// </summary>
public interface IAppPaths
{
    /// <summary>Da li radi prenosivi režim (podaci u folderu programa).</summary>
    bool IsPortable { get; }

    /// <summary>Koren svih podataka programa.</summary>
    string RootDirectory { get; }

    /// <summary>Fajl podešavanja (<c>settings.json</c>).</summary>
    string SettingsFile { get; }

    /// <summary>Fajl stanja sesije (<c>session.json</c>).</summary>
    string SessionFile { get; }

    /// <summary>Keš izmerene glasnoće pesama (<c>loudness.json</c>), za normalizaciju.</summary>
    string LoudnessCacheFile { get; }

    /// <summary>
    /// Sačuvan indeks fajlova za pretragu (<c>search-index.bin</c>), kad Everything ne radi: pri otvaranju prozora
    /// "Search" rezultati su odmah tu, a indeks se u pozadini osveži.
    /// </summary>
    string SearchIndexFile { get; }

    /// <summary>
    /// M3U fajlovi otvorenih plejlisti (<c>playlists</c>): program u njima čuva pesme plejlisti između pokretanja,
    /// a sesija pamti koji fajl pripada kojoj plejlisti.
    /// </summary>
    string PlaylistsDirectory { get; }

    /// <summary>Keš skinutih YouTube pesama.</summary>
    string CacheDirectory { get; }

    /// <summary>Spoljni alati (<c>yt-dlp</c>, Deno).</summary>
    string ToolsDirectory { get; }

    /// <summary>Logovi.</summary>
    string LogsDirectory { get; }
}
