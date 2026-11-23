namespace VukinamP.UI.MediaControls;

/// <summary>Stanje plejera kako ga vide Windows medijske kontrole.</summary>
public enum MediaPlaybackState
{
    /// <summary>Nema pesme (posle "Clear all", prazne plejliste): kontrole ne prikazuju ništa.</summary>
    Closed,

    /// <summary>Zaustavljeno, a poslednja pesma je poznata (Play je pušta).</summary>
    Stopped,

    /// <summary>Pesma se otvara (npr. YouTube skidanje), još ništa ne svira.</summary>
    Changing,

    Playing,
    Paused,
}
