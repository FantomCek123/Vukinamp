namespace VukinamP.Playback.Player;

/// <summary>Stanje plejera za prikaz.</summary>
public enum PlayerStatus
{
    /// <summary>Ništa ne svira (posle Stop, na kraju spiska, pri pokretanju).</summary>
    Stopped,

    /// <summary>Pesma se otvara, a nijedna druga ne svira (npr. prvi Play).</summary>
    Loading,

    Playing,

    Paused,
}
