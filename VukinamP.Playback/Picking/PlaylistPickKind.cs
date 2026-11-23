namespace VukinamP.Playback.Picking;

/// <summary>Kako je plejlista izabrana.</summary>
public enum PlaylistPickKind
{
    /// <summary>Nijedna plejlista nema pesmu za puštanje.</summary>
    None,

    /// <summary>Izbor deficit metodom među plejlistama sa težinom.</summary>
    Weighted,

    /// <summary>Plejliste sa težinom su prazne ili iscrpljene, pa je uzeta sledeća po redu koja ima pesme.</summary>
    Fallback,
}
