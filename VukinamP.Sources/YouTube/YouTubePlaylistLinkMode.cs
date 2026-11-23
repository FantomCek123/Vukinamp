namespace VukinamP.Sources.YouTube;

/// <summary>Šta se dodaje kad link sadrži i video i plejlistu (video otvoren iz plejliste).</summary>
public enum YouTubePlaylistLinkMode
{
    /// <summary>Cela plejlista (podrazumevano).</summary>
    WholePlaylist,

    /// <summary>Samo video iz linka.</summary>
    VideoOnly,
}
