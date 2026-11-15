namespace VuknamP.UI.Visualization;

/// <summary>
/// Jedan vizualizator: šta se crta (<see cref="Shape"/>, <see cref="Symmetry"/>), kako stara slika teče (širenje,
/// okretanje, podizanje, bočno pomeranje, vrtlozi) i kojim bojama. Brzine su po sličici od 1/30 s; bas (0–1) ih pojačava.
/// </summary>
public sealed record VisualizerPreset
{
    /// <summary>Opisno ime (za dnevnik i testove; korisnik ne bira vizualizatore).</summary>
    public required string Name { get; init; }

    public required WaveShape Shape { get; init; }

    /// <summary>Pravi paletu (duga ima svoje stanje, pa svaki vizualizator dobija svoju).</summary>
    public required Func<VisualizerPalette> CreatePalette { get; init; }

    public VisualizerSymmetry Symmetry { get; init; }

    /// <summary>Crtač oblika umesto talasa (<see cref="Shape"/> se tada ne koristi); null: crta se talas.</summary>
    public Func<IFeedbackDrawer>? CreateDrawer { get; init; }

    /// <summary>Koliko slike ostane posle sličice (ostatak tamni).</summary>
    public float Decay { get; init; } = 0.94f;

    /// <summary>Širenje od sredine na sve strane (deo udaljenosti); negativno tone ka sredini.</summary>
    public float RadialZoom { get; init; }

    /// <summary>Dodatno širenje od sredine sa basom.</summary>
    public float BassRadialZoom { get; init; }

    /// <summary>Širenje od središnje vodoravne linije (gore i dole).</summary>
    public float VerticalZoom { get; init; }

    public float BassVerticalZoom { get; init; }

    /// <summary>Širenje od središnje uspravne linije (levo i desno).</summary>
    public float HorizontalZoom { get; init; }

    /// <summary>Okretanje oko sredine, u radijanima.</summary>
    public float Rotation { get; init; }

    /// <summary>Podizanje slike, kao deo visine (plamen); negativno spušta (kiša).</summary>
    public float Rise { get; init; }

    public float BassRise { get; init; }

    /// <summary>Pomeranje udesno, kao deo širine; negativno ulevo.</summary>
    public float Drift { get; init; }

    /// <summary>Vrtlozi, u pikselima unutrašnje slike.</summary>
    public float Turbulence { get; init; } = 0.5f;

    public float BassTurbulence { get; init; } = 1f;

    /// <summary>Najveći otklon talasa, kao deo visine (ili poluprečnika kod kruga).</summary>
    public float WaveHeight { get; init; } = 0.36f;

    /// <summary>Gde je osnovna linija vodoravnog talasa, kao deo visine (0,5 je sredina).</summary>
    public float WaveCenter { get; init; } = 0.5f;
}
