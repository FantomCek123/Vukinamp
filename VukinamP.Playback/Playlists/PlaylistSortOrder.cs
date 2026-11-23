namespace VukinamP.Playback.Playlists;

/// <summary>Način sortiranja plejliste (meni "Sort" u prozoru plejliste, kao u Winampu).</summary>
public enum PlaylistSortOrder
{
    /// <summary>Po naslovu (bez naslova: po imenu fajla).</summary>
    Title,

    /// <summary>Po izvođaču, pa po naslovu; pesme bez izvođača na kraju.</summary>
    Artist,

    /// <summary>Po imenu fajla (YouTube: po naslovu).</summary>
    FileName,

    /// <summary>Po celoj putanji i imenu fajla (YouTube: po linku).</summary>
    Path,

    /// <summary>Po trajanju, kraće prvo; nepoznato trajanje na kraju.</summary>
    Duration,

    /// <summary>Obrnut trenutni redosled.</summary>
    Reverse,

    /// <summary>Nasumičan redosled.</summary>
    Random,

    /// <summary>Redosled kojim su pesme dodate, pre sortiranja (<see cref="Playlist.RestoreOriginalOrder"/>).</summary>
    Original,
}
