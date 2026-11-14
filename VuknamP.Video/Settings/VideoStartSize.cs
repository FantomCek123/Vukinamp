namespace VuknamP.Video.Settings;

/// <summary>Veličina prozora "Video" kad krene nova pesma sa slikom.</summary>
public enum VideoStartSize
{
    /// <summary>Polovina veličine videa (podrazumevano, želja korisnika posle koraka 34).</summary>
    HalfSize,

    /// <summary>Veličina videa (1×).</summary>
    NormalSize,

    /// <summary>Dvostruka veličina videa (2×).</summary>
    DoubleSize,

    /// <summary>Ceo ekran.</summary>
    Fullscreen,

    /// <summary>Prozor zadržava veličinu koju mu je korisnik dao.</summary>
    Keep,
}
