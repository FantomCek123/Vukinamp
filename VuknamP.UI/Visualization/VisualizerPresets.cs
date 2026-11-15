namespace VuknamP.UI.Visualization;

/// <summary>Svi vizualizatori prozora "Visualization", redom kojim se nude u meniju.</summary>
public static class VisualizerPresets
{
    public static IReadOnlyList<VisualizerPreset> All { get; } =
    [
        new()
        {
            Kind = VisualizerKind.SmokeAndLightning,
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
            Kind = VisualizerKind.RainbowTunnel,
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
            Kind = VisualizerKind.SunRing,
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
            Kind = VisualizerKind.LissajousDrift,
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
            Kind = VisualizerKind.Aurora,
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
            Kind = VisualizerKind.BurningBars,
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
            Kind = VisualizerKind.NeonSpiral,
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
    ];

    /// <summary>Vizualizator po vrsti (nepoznata vrsta daje prvi).</summary>
    public static VisualizerPreset Get(VisualizerKind kind) => All.FirstOrDefault(preset => preset.Kind == kind) ?? All[0];

    public static int IndexOf(VisualizerKind kind) => Math.Max(0, All.ToList().FindIndex(preset => preset.Kind == kind));
}
