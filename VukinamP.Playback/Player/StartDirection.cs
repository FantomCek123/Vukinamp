namespace VukinamP.Playback.Player;

/// <summary>U kom smeru kontroler nastavlja kad pesma ne može da se pusti.</summary>
internal enum StartDirection
{
    /// <summary>Sledeća pesma (Next, kraj pesme, ručni izbor).</summary>
    Forward,

    /// <summary>Prethodna pesma iz istorije (Prev).</summary>
    Back,
}
