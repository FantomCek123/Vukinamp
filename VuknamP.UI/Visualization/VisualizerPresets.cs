namespace VuknamP.UI.Visualization;

/// <summary>
/// Svi vizualizatori prozora "Visualization" (<see cref="Count"/>, zahtev korisnika: "tipa 100 vizualizatora koji se
/// menjaju sami"). Prvih sedam je ručno podešeno; ostali se slažu od toka (dim, širenje, vrtlog, plamen, kiša...),
/// oblika (talas, krug, spirala, zraci, varnice...), boja i simetrije, uvek istim redom (seme
/// <see cref="GeneratorSeed"/>), bez ponovljenog sklopa.
/// </summary>
public static class VisualizerPresets
{
    public const int Count = 100;

    private const int GeneratorSeed = 2026;

    // Udeo vizualizatora bez simetrije među složenim (ostali su ogledalo ili kaleidoskop).
    private const double NoSymmetryShare = 0.4;

    private static readonly (string Name, Func<VisualizerPalette> Create)[] Palettes =
    [
        ("Smoke", VisualizerPalette.Smoke),
        ("Fire", VisualizerPalette.Fire),
        ("Aurora", VisualizerPalette.Aurora),
        ("Ice", VisualizerPalette.Ice),
        ("Neon", VisualizerPalette.Neon),
        ("Rainbow", VisualizerPalette.Rainbow),
        ("Prism", VisualizerPalette.RainbowFast),
        ("Gold", VisualizerPalette.Gold),
        ("Toxic", VisualizerPalette.Toxic),
        ("Ocean", VisualizerPalette.Ocean),
        ("Sunset", VisualizerPalette.Sunset),
        ("Crimson", VisualizerPalette.Crimson),
        ("Silver", VisualizerPalette.Silver),
        ("Electric", VisualizerPalette.Electric),
        ("Candy", VisualizerPalette.Candy),
    ];

    private static readonly VisualizerPreset[] Flows =
    [
        Flow("smoke") with { Decay = 0.94f, VerticalZoom = 0.009f, BassVerticalZoom = 0.025f, HorizontalZoom = 0.004f, Turbulence = 0.7f, BassTurbulence = 1.6f },
        Flow("bloom") with { Decay = 0.93f, RadialZoom = 0.025f, BassRadialZoom = 0.04f, Turbulence = 0.3f, BassTurbulence = 0.6f },
        Flow("implosion") with { Decay = 0.95f, RadialZoom = -0.018f, BassRadialZoom = -0.025f, Turbulence = 0.4f, BassTurbulence = 0.8f },
        Flow("spin") with { Decay = 0.94f, RadialZoom = 0.01f, BassRadialZoom = 0.02f, Rotation = 0.03f, Turbulence = 0.3f, BassTurbulence = 0.5f },
        Flow("counterspin") with { Decay = 0.94f, RadialZoom = 0.012f, BassRadialZoom = 0.02f, Rotation = -0.035f, Turbulence = 0.3f, BassTurbulence = 0.5f },
        Flow("vortex") with { Decay = 0.95f, RadialZoom = -0.02f, BassRadialZoom = -0.02f, Rotation = 0.05f, Turbulence = 0.3f, BassTurbulence = 0.5f },
        Flow("flames") with { Decay = 0.91f, Rise = 0.007f, BassRise = 0.006f, Turbulence = 0.8f, BassTurbulence = 1.2f },
        Flow("rain") with { Decay = 0.93f, Rise = -0.006f, BassRise = -0.006f, Turbulence = 0.5f, BassTurbulence = 0.8f },
        Flow("drift") with { Decay = 0.95f, Drift = 0.006f, Turbulence = 0.6f, BassTurbulence = 1f },
        Flow("calm") with { Decay = 0.965f, RadialZoom = 0.006f, BassRadialZoom = 0.012f, Turbulence = 0.2f, BassTurbulence = 0.4f },
        Flow("storm") with { Decay = 0.93f, RadialZoom = 0.005f, Turbulence = 1.6f, BassTurbulence = 2.5f },
        Flow("ripple") with { Decay = 0.94f, VerticalZoom = 0.015f, BassVerticalZoom = 0.02f, Rotation = 0.01f, Turbulence = 0.5f, BassTurbulence = 1f },
    ];

    private static readonly (WaveShape Shape, string Name)[] Shapes =
    [
        (WaveShape.Horizontal, "wave"),
        (WaveShape.Circle, "ring"),
        (WaveShape.SpectrumRing, "sun"),
        (WaveShape.Lissajous, "knot"),
        (WaveShape.SpectrumBars, "bars"),
        (WaveShape.Vertical, "pillar"),
        (WaveShape.Spiral, "spiral"),
        (WaveShape.Sparks, "sparks"),
        (WaveShape.Cross, "cross"),
        (WaveShape.DoubleWave, "twin waves"),
    ];

    private static readonly VisualizerSymmetry[] Symmetries =
    [
        VisualizerSymmetry.MirrorLeftRight,
        VisualizerSymmetry.MirrorTopBottom,
        VisualizerSymmetry.Quad,
    ];

    public static IReadOnlyList<VisualizerPreset> All { get; } = Create();

    private static VisualizerPreset Flow(string name) =>
        new() { Name = name, Shape = WaveShape.Horizontal, CreatePalette = VisualizerPalette.Smoke };

    private static VisualizerPreset[] Create()
    {
        var presets = new List<VisualizerPreset>(Count)
        {
            new()
            {
                Name = "Smoke and lightning",
                Shape = WaveShape.Horizontal,
                CreatePalette = VisualizerPalette.Smoke,
                Decay = 0.94f,
                VerticalZoom = 0.009f,
                BassVerticalZoom = 0.025f,
                HorizontalZoom = 0.004f,
                Turbulence = 0.7f,
                BassTurbulence = 1.6f,
            },
            new()
            {
                Name = "Rainbow tunnel",
                Shape = WaveShape.Circle,
                CreatePalette = VisualizerPalette.Rainbow,
                Decay = 0.93f,
                RadialZoom = 0.025f,
                BassRadialZoom = 0.04f,
                Rotation = 0.02f,
                Turbulence = 0.3f,
                BassTurbulence = 0.6f,
                WaveHeight = 0.5f,
            },
            new()
            {
                Name = "Sun ring",
                Shape = WaveShape.SpectrumRing,
                CreatePalette = VisualizerPalette.Fire,
                Decay = 0.92f,
                RadialZoom = 0.02f,
                BassRadialZoom = 0.03f,
                Rotation = -0.012f,
                Turbulence = 0.5f,
                BassTurbulence = 1f,
            },
            new()
            {
                Name = "Lissajous drift",
                Shape = WaveShape.Lissajous,
                CreatePalette = VisualizerPalette.Ice,
                Decay = 0.95f,
                RadialZoom = -0.015f,
                BassRadialZoom = -0.02f,
                Rotation = 0.015f,
                Turbulence = 0.4f,
                BassTurbulence = 0.8f,
                WaveHeight = 0.42f,
            },
            new()
            {
                Name = "Aurora",
                Shape = WaveShape.Horizontal,
                CreatePalette = VisualizerPalette.Aurora,
                Decay = 0.955f,
                HorizontalZoom = 0.002f,
                Rise = 0.006f,
                BassRise = 0.008f,
                Turbulence = 1.2f,
                BassTurbulence = 1.5f,
                WaveHeight = 0.15f,
                WaveCenter = 0.78f,
            },
            new()
            {
                Name = "Burning bars",
                Shape = WaveShape.SpectrumBars,
                CreatePalette = VisualizerPalette.Fire,
                Decay = 0.9f,
                Rise = 0.007f,
                BassRise = 0.006f,
                Turbulence = 0.8f,
                BassTurbulence = 1.2f,
            },
            new()
            {
                Name = "Neon spiral",
                Shape = WaveShape.Circle,
                CreatePalette = VisualizerPalette.Neon,
                Decay = 0.94f,
                RadialZoom = -0.02f,
                BassRadialZoom = -0.025f,
                Rotation = 0.05f,
                Turbulence = 0.3f,
                BassTurbulence = 0.5f,
                WaveHeight = 0.35f,
            },
        };

        // Složeni: oblik ide redom (svaki je jednako zastupljen), a tok, boje i simetrija nasumično, bez ponavljanja.
        var random = new Random(GeneratorSeed);
        // Talas sa tokom dima i bojama dima je već prvi, ručno podešen.
        var used = new HashSet<(int Shape, int Flow, int Palette, VisualizerSymmetry Symmetry)> { (0, 0, 0, VisualizerSymmetry.None) };
        var shapeIndex = 0;
        while (presets.Count < Count)
        {
            var shape = shapeIndex++ % Shapes.Length;
            var flow = random.Next(Flows.Length);
            var palette = random.Next(Palettes.Length);
            var symmetry = random.NextDouble() < NoSymmetryShare ? VisualizerSymmetry.None : Symmetries[random.Next(Symmetries.Length)];
            if (!used.Add((shape, flow, palette, symmetry)))
            {
                continue;
            }

            var (paletteName, createPalette) = Palettes[palette];
            var (waveShape, shapeName) = Shapes[shape];
            presets.Add(Flows[flow] with
            {
                Name = $"{paletteName} {shapeName} {Flows[flow].Name}" + symmetry switch
                {
                    VisualizerSymmetry.MirrorLeftRight => " (mirror)",
                    VisualizerSymmetry.MirrorTopBottom => " (reflection)",
                    VisualizerSymmetry.Quad => " (kaleidoscope)",
                    _ => string.Empty,
                },
                Shape = waveShape,
                CreatePalette = createPalette,
                Symmetry = symmetry,
            });
        }

        return [.. presets];
    }
}
