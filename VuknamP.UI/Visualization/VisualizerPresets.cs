namespace VuknamP.UI.Visualization;

/// <summary>
/// Svi vizualizatori prozora "Visualization" (<see cref="Count"/>; zahtevi korisnika: "tipa 100 vizualizatora koji se
/// menjaju sami", pa "svi su slični, hoću i svakakve oblike, fraktale"). Vrste: fraktali (Julia, zumiranje u Mandelbrot
/// i Burning ship, IFS: paprat, Sierpinski, zmaj..., fraktalno drvo), polja (plazma, tunel, metaball mrlje,
/// interferencija, spektrogram), 3D žice, zvezde i čestice, i talasi sa tragom (<see cref="WaveCount"/>: sedam ručno
/// podešenih, ostali složeni od toka, oblika, boja i simetrije, uvek istim redom, seme <see cref="GeneratorSeed"/>).
/// </summary>
public static class VisualizerPresets
{
    public const int Count = 100;

    /// <summary>Koliko je talasa sa tragom (ostalo su druge vrste).</summary>
    public const int WaveCount = 28;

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

    /// <summary>Talasi sa tragom (deo skupa).</summary>
    public static IReadOnlyList<VisualizerPreset> Waves { get; } = CreateWaves();

    public static IReadOnlyList<VisualizerDefinition> All { get; } = CreateAll();

    private static VisualizerPreset Flow(string name) =>
        new() { Name = name, Shape = WaveShape.Horizontal, CreatePalette = VisualizerPalette.Smoke };

    private static VisualizerPreset[] CreateWaves()
    {
        var presets = new List<VisualizerPreset>(WaveCount)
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
        while (presets.Count < WaveCount)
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

    private static VisualizerDefinition[] CreateAll()
    {
        var all = new List<VisualizerDefinition>(Count);
        all.AddRange(Waves.Select(preset => Feedback("Wave", preset)));

        // 3D žice sa tragom.
        all.Add(Drawn("Wireframe", "Electric cube", VisualizerPalette.Electric, "spin", () => new WireframeDrawer(WireModel.Cube())));
        all.Add(Drawn("Wireframe", "Neon octahedron", VisualizerPalette.Neon, "calm", () => new WireframeDrawer(WireModel.Octahedron(), 1.3f)));
        all.Add(Drawn("Wireframe", "Golden icosahedron", VisualizerPalette.Gold, "bloom", () => new WireframeDrawer(WireModel.Icosahedron())));
        all.Add(Drawn("Wireframe", "Ocean torus", VisualizerPalette.Ocean, "calm", () => new WireframeDrawer(WireModel.Torus(), 0.8f)));
        all.Add(Drawn("Wireframe", "Aurora sphere", VisualizerPalette.Aurora, "implosion", () => new WireframeDrawer(WireModel.Sphere())));
        all.Add(Drawn("Wireframe", "Fire star", VisualizerPalette.Fire, "counterspin", () => new WireframeDrawer(WireModel.Star(), 1.2f)));
        all.Add(Drawn("Wireframe", "Prism icosahedron (kaleidoscope)", VisualizerPalette.RainbowFast, "vortex", () => new WireframeDrawer(WireModel.Icosahedron(), 0.7f), VisualizerSymmetry.Quad));

        // Zvezde.
        all.Add(Drawn("Starfield", "Silver starfield", VisualizerPalette.Silver, "calm", () => new StarfieldDrawer(), decay: 0.8f));
        all.Add(Drawn("Starfield", "Electric warp", VisualizerPalette.Electric, "calm", () => new StarfieldDrawer(500, 0.3f), decay: 0.86f));
        all.Add(Drawn("Starfield", "Rainbow hyperspace", VisualizerPalette.Rainbow, "calm", () => new StarfieldDrawer(600, -0.15f), decay: 0.88f));
        all.Add(Drawn("Starfield", "Fire comets", VisualizerPalette.Fire, "bloom", () => new StarfieldDrawer(250), decay: 0.9f));

        // Fraktalno drveće.
        all.Add(Drawn("Tree", "Toxic tree", VisualizerPalette.Toxic, "calm", () => new FractalTreeDrawer(TreeLayout.Lone), decay: 0.85f));
        all.Add(Drawn("Tree", "Golden twin trees", VisualizerPalette.Gold, "calm", () => new FractalTreeDrawer(TreeLayout.Twin), decay: 0.85f));
        all.Add(Drawn("Tree", "Neon snowflake", VisualizerPalette.Neon, "spin", () => new FractalTreeDrawer(TreeLayout.Radial)));
        all.Add(Drawn("Tree", "Ice tree (reflection)", VisualizerPalette.Ice, "ripple", () => new FractalTreeDrawer(TreeLayout.Lone), VisualizerSymmetry.MirrorTopBottom));

        // IFS fraktali.
        all.Add(Drawn("IFS", "Fern", VisualizerPalette.Toxic, "calm", () => new IfsDrawer(IfsKind.Fern, 0.05f), decay: 0.9f));
        all.Add(Drawn("IFS", "Sierpinski triangle", VisualizerPalette.Electric, "calm", () => new IfsDrawer(IfsKind.SierpinskiTriangle, 0.15f), decay: 0.88f));
        all.Add(Drawn("IFS", "Sierpinski carpet", VisualizerPalette.Gold, "calm", () => new IfsDrawer(IfsKind.SierpinskiCarpet, -0.1f), decay: 0.88f));
        all.Add(Drawn("IFS", "Dragon", VisualizerPalette.Fire, "calm", () => new IfsDrawer(IfsKind.Dragon, 0.12f), decay: 0.9f));
        all.Add(Drawn("IFS", "Levy curve", VisualizerPalette.Ocean, "calm", () => new IfsDrawer(IfsKind.LevyCurve, -0.12f), decay: 0.9f));
        all.Add(Drawn("IFS", "Crystal", VisualizerPalette.Ice, "calm", () => new IfsDrawer(IfsKind.Crystal, 0.2f), decay: 0.88f));

        // Čestice.
        all.Add(Drawn("Particles", "Ocean fountain", VisualizerPalette.Ocean, "calm", () => new FountainDrawer(FountainLayout.Fountain), decay: 0.86f));
        all.Add(Drawn("Particles", "Candy twin fountains", VisualizerPalette.Candy, "calm", () => new FountainDrawer(FountainLayout.Twin), decay: 0.86f));
        all.Add(Drawn("Particles", "Rainbow fireworks", VisualizerPalette.Rainbow, "bloom", () => new FountainDrawer(FountainLayout.Fireworks), decay: 0.88f));

        // Julia fraktali: c kruži oko tačke (poznati lepi oblici: zec, morski konjic, dendrit...).
        all.Add(Field("Julia", "Rainbow Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.Rainbow(), w, h, 0f, 0f, 0.7885f, 0.12f)));
        all.Add(Field("Julia", "Fire Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.Fire(), w, h, 0f, 0f, 0.7885f, -0.09f, 1.4f, 0.05f)));
        all.Add(Field("Julia", "Seahorse Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.Ice(), w, h, -0.75f, 0f, 0.12f, 0.3f, 1.2f)));
        all.Add(Field("Julia", "Rabbit Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.Neon(), w, h, -0.123f, 0.745f, 0.05f, 0.4f)));
        all.Add(Field("Julia", "Golden Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.Gold(), w, h, 0.28f, 0f, 0.02f, 0.5f, 1.3f)));
        all.Add(Field("Julia", "Electric Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.Electric(), w, h, -0.4f, 0.6f, 0.08f, 0.35f, 1f, -0.04f)));
        all.Add(Field("Julia", "Ocean Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.Ocean(), w, h, -0.8f, 0.156f, 0.04f, 0.45f, 1.2f)));
        all.Add(Field("Julia", "Prism Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.RainbowFast(), w, h, 0f, 0f, 0.7885f, 0.2f, 0.8f, -0.08f)));
        all.Add(Field("Julia", "Sunset Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.Sunset(), w, h, -1.25f, 0f, 0.08f, 0.3f, 1.1f)));
        all.Add(Field("Julia", "Candy Julia", (w, h) => new JuliaVisualizer(VisualizerPalette.Candy(), w, h, 0.355f, 0.355f, 0.03f, 0.5f, 1.2f, 0.06f)));

        // Zumiranje u Mandelbrot i Burning ship, ka tačkama na ivici.
        all.Add(Field("Mandelbrot", "Seahorse valley zoom", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Rainbow(), w, h, -0.743643887037151, 0.131825904205330)));
        all.Add(Field("Mandelbrot", "Spiral zoom", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Fire(), w, h, -0.77568377, 0.13646737, 22)));
        all.Add(Field("Mandelbrot", "Antenna zoom", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Ice(), w, h, -1.768778833, -0.001738996, 28)));
        all.Add(Field("Mandelbrot", "Elephant valley zoom", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Gold(), w, h, 0.2549870375144766, -0.0005679790528465, 24)));
        all.Add(Field("Mandelbrot", "Mini-brot zoom", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Electric(), w, h, -1.25066, 0.02012, 26)));
        all.Add(Field("Mandelbrot", "Northern bulb zoom", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Neon(), w, h, -0.10109636384562, 0.95628651080914, 25)));
        all.Add(Field("Mandelbrot", "Tendril zoom", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Ocean(), w, h, -0.16070135, 1.0375665, 23)));
        all.Add(Field("Mandelbrot", "Double spiral zoom", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Sunset(), w, h, -0.7453, 0.1127, 24)));
        all.Add(Field("Burning ship", "Burning ship", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Fire(), w, h, -1.7626, -0.0281, 22, burningShip: true)));
        all.Add(Field("Burning ship", "Ghost ship", (w, h) => new MandelbrotVisualizer(VisualizerPalette.Silver(), w, h, -1.941, -0.0005, 24, burningShip: true)));

        // Plazma.
        all.Add(Field("Plasma", "Rainbow plasma", (w, h) => new PlasmaVisualizer(VisualizerPalette.Rainbow(), w, h, 0.06f, 1f, bands: true)));
        all.Add(Field("Plasma", "Ocean plasma", (w, h) => new PlasmaVisualizer(VisualizerPalette.Ocean(), w, h, 0.04f, 0.7f, bands: false)));
        all.Add(Field("Plasma", "Prism plasma", (w, h) => new PlasmaVisualizer(VisualizerPalette.RainbowFast(), w, h, 0.09f, 1.4f, bands: true)));
        all.Add(Field("Plasma", "Sunset plasma", (w, h) => new PlasmaVisualizer(VisualizerPalette.Sunset(), w, h, 0.05f, 0.8f, bands: false)));
        all.Add(Field("Plasma", "Electric plasma", (w, h) => new PlasmaVisualizer(VisualizerPalette.Electric(), w, h, 0.07f, 1.1f, bands: false)));
        all.Add(Field("Plasma", "Candy plasma", (w, h) => new PlasmaVisualizer(VisualizerPalette.Candy(), w, h, 0.03f, 0.5f, bands: true)));
        all.Add(Field("Plasma", "Lava plasma", (w, h) => new PlasmaVisualizer(VisualizerPalette.Fire(), w, h, 0.08f, 1.2f, bands: false)));

        // Tuneli.
        all.Add(Field("Tunnel", "Fire ring tunnel", (w, h) => new TunnelVisualizer(VisualizerPalette.Fire(), w, h, TunnelPattern.Rings, 0.8f, 0.05f, 8)));
        all.Add(Field("Tunnel", "Checker tunnel", (w, h) => new TunnelVisualizer(VisualizerPalette.Silver(), w, h, TunnelPattern.Checker, 0.6f, 0.1f, 12)));
        all.Add(Field("Tunnel", "Rainbow spiral tunnel", (w, h) => new TunnelVisualizer(VisualizerPalette.Rainbow(), w, h, TunnelPattern.Spiral, 0.7f, 0.15f, 3)));
        all.Add(Field("Tunnel", "Ocean stripe tunnel", (w, h) => new TunnelVisualizer(VisualizerPalette.Ocean(), w, h, TunnelPattern.Stripes, 0.9f, -0.12f, 10)));
        all.Add(Field("Tunnel", "Neon wave tunnel", (w, h) => new TunnelVisualizer(VisualizerPalette.Neon(), w, h, TunnelPattern.Waves, 0.7f, 0.08f, 6)));
        all.Add(Field("Tunnel", "Golden vortex tunnel", (w, h) => new TunnelVisualizer(VisualizerPalette.Gold(), w, h, TunnelPattern.Spiral, 1.1f, -0.3f, 5)));
        all.Add(Field("Tunnel", "Prism checker tunnel", (w, h) => new TunnelVisualizer(VisualizerPalette.RainbowFast(), w, h, TunnelPattern.Checker, 0.9f, -0.2f, 16)));

        // Metaball mrlje.
        all.Add(Field("Metaballs", "Lava lamp", (w, h) => new MetaballsVisualizer(VisualizerPalette.Fire(), w, h, 5, 0.6f)));
        all.Add(Field("Metaballs", "Toxic blobs", (w, h) => new MetaballsVisualizer(VisualizerPalette.Toxic(), w, h, 7, 0.8f)));
        all.Add(Field("Metaballs", "Candy blobs", (w, h) => new MetaballsVisualizer(VisualizerPalette.Candy(), w, h, 4, 0.5f)));
        all.Add(Field("Metaballs", "Electric blobs", (w, h) => new MetaballsVisualizer(VisualizerPalette.Electric(), w, h, 8, 1f)));
        all.Add(Field("Metaballs", "Ocean blobs", (w, h) => new MetaballsVisualizer(VisualizerPalette.Ocean(), w, h, 6, 0.7f)));
        all.Add(Field("Metaballs", "Rainbow blobs", (w, h) => new MetaballsVisualizer(VisualizerPalette.Rainbow(), w, h, 6, 0.9f)));

        // Interferencija.
        all.Add(Field("Interference", "Ripples", (w, h) => new InterferenceVisualizer(VisualizerPalette.Ocean(), w, h, 2, 1f)));
        all.Add(Field("Interference", "Moire", (w, h) => new InterferenceVisualizer(VisualizerPalette.Silver(), w, h, 3, 1.4f)));
        all.Add(Field("Interference", "Neon interference", (w, h) => new InterferenceVisualizer(VisualizerPalette.Neon(), w, h, 4, 0.9f)));
        all.Add(Field("Interference", "Golden ripples", (w, h) => new InterferenceVisualizer(VisualizerPalette.Gold(), w, h, 3, 0.7f)));
        all.Add(Field("Interference", "Prism interference", (w, h) => new InterferenceVisualizer(VisualizerPalette.RainbowFast(), w, h, 2, 1.6f)));

        // Spektrogram.
        all.Add(Field("Spectrogram", "Fire waterfall", (w, h) => new SpectrogramVisualizer(VisualizerPalette.Fire(), w, h, SpectrogramLayout.Waterfall)));
        all.Add(Field("Spectrogram", "Electric mirror spectrogram", (w, h) => new SpectrogramVisualizer(VisualizerPalette.Electric(), w, h, SpectrogramLayout.Mirror)));
        all.Add(Field("Spectrogram", "Rainbow radial spectrogram", (w, h) => new SpectrogramVisualizer(VisualizerPalette.Rainbow(), w, h, SpectrogramLayout.Radial)));

        return [.. all];
    }

    private static VisualizerDefinition Feedback(string family, VisualizerPreset preset) =>
        new(preset.Name, family, (width, height) => new FeedbackVisualizer(preset, width, height));

    private static VisualizerDefinition Field(string family, string name, Func<int, int, IVisualizer> create) =>
        new(name, family, create);

    // Oblik koji crta crtač, sa tokom iz Flows (po imenu); slabljenje se može zadati posebno (kraći trag).
    private static VisualizerDefinition Drawn(
        string family,
        string name,
        Func<VisualizerPalette> palette,
        string flow,
        Func<IFeedbackDrawer> drawer,
        VisualizerSymmetry symmetry = VisualizerSymmetry.None,
        float? decay = null)
    {
        var template = Flows.First(candidate => candidate.Name == flow);
        var preset = template with
        {
            Name = name,
            CreatePalette = palette,
            CreateDrawer = drawer,
            Symmetry = symmetry,
            Decay = decay ?? template.Decay,
        };
        return Feedback(family, preset);
    }
}
