namespace VuknamP.UI.Visualization;

/// <summary>Vizualizatori prozora "Visualization" (kao preseti u Winamp vizualizacijama); vidi <see cref="VisualizerPresets"/>.</summary>
public enum VisualizerKind
{
    /// <summary>Munja od talasa sa plavim dimom koji se diže i spušta.</summary>
    SmokeAndLightning,

    /// <summary>Talas u krugu, tunel koji se širi i okreće, duginih boja.</summary>
    RainbowTunnel,

    /// <summary>Spektar kao zraci oko sunca, vatrene boje.</summary>
    SunRing,

    /// <summary>Talas prema samom sebi (Lissajous) koji tone ka sredini, ledene boje.</summary>
    LissajousDrift,

    /// <summary>Talas pri dnu koji se diže kao polarna svetlost.</summary>
    Aurora,

    /// <summary>Stubići spektra pri dnu koji gore i dižu se kao plamen.</summary>
    BurningBars,

    /// <summary>Krug koji se brzo vrti i tone, neon boje.</summary>
    NeonSpiral,
}
