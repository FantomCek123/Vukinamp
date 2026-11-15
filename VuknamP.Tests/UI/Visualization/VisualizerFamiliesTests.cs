using System.Drawing;
using VuknamP.UI.Visualization;

namespace VuknamP.Tests.UI.Visualization;

/// <summary>Sve vrste vizualizatora (fraktali, polja, 3D, čestice): svaki crta nešto od zvuka i ne puca.</summary>
public sealed class VisualizerFamiliesTests
{
    private const int Width = 64;
    private const int Height = 36;
    private static readonly TimeSpan Frame = TimeSpan.FromSeconds(1.0 / 30);
    private static readonly int Black = Color.Black.ToArgb();

    [Theory]
    [MemberData(nameof(AllIndexes))]
    public void EveryVisualizer_DrawsSomething(int index)
    {
        var definition = VisualizerPresets.All[index];
        var visualizer = definition.Create(Width, Height);
        var pixels = new int[Width * Height];

        Run(visualizer, frames: 20);
        visualizer.Render(pixels);

        Assert.Equal(Width, visualizer.Width);
        Assert.True(pixels.Count(pixel => pixel != Black) > Width, $"{definition.Name} ({definition.Family}) je skoro crn.");
    }

    [Theory]
    [MemberData(nameof(AllIndexes))]
    public void EveryVisualizer_SurvivesResizeAndSilence(int index)
    {
        var visualizer = VisualizerPresets.All[index].Create(Width, Height);
        Run(visualizer, frames: 3);

        visualizer.Resize(40, 22);
        visualizer.Step([], new float[48], 0f, Frame);
        var pixels = new int[40 * 22];
        visualizer.Render(pixels);

        Assert.Equal(40, visualizer.Width);
        Assert.Equal(22, visualizer.Height);
    }

    // Julia: unutrašnjost je tamna, a ivica i okolina obojene.
    [Fact]
    public void Julia_HasDarkInsideAndColoredOutside()
    {
        var julia = new JuliaVisualizer(VisualizerPalette.Fire(), Width, Height, -0.123f, 0.745f, 0f, 0f);

        julia.Step(Wave(), Spectrum(), 0f, Frame);

        var field = julia.Intensity.ToArray();
        Assert.Contains(field, value => value == 0f);
        Assert.Contains(field, value => value > 0.3f);
    }

    // Mandelbrot zumira: posle nekoliko sekundi slika je drugačija, a polje je u pola veličine.
    [Fact]
    public void Mandelbrot_ZoomsOverTime()
    {
        var mandelbrot = new MandelbrotVisualizer(VisualizerPalette.Ice(), Width, Height, -0.743643887037151, 0.131825904205330);
        mandelbrot.Step(Wave(), Spectrum(), 0f, Frame);
        var before = mandelbrot.Intensity.ToArray();

        for (var i = 0; i < 150; i++)
        {
            mandelbrot.Step(Wave(), Spectrum(), 0f, Frame);
        }

        Assert.Equal(Width / 2, mandelbrot.FieldWidth);
        Assert.NotEqual(before, mandelbrot.Intensity.ToArray());
    }

    // Spektrogram: najnoviji red (dole) prati spektar, niski tonovi levo.
    [Fact]
    public void Spectrogram_NewestRowFollowsSpectrum()
    {
        var spectrogram = new SpectrogramVisualizer(VisualizerPalette.Fire(), Width, Height, SpectrogramLayout.Waterfall);
        var spectrum = new float[48];
        spectrum[0] = 1f;

        spectrogram.Step(Wave(), spectrum, 0f, Frame);

        var bottom = spectrogram.Intensity.Slice((Height - 1) * Width, Width).ToArray();
        Assert.True(bottom[0] > 0.8f);
        Assert.Equal(0f, bottom[^1]);
    }

    [Fact]
    public void WireModels_HaveRightShape()
    {
        AssertModel(WireModel.Cube(), vertices: 8, edges: 12);
        AssertModel(WireModel.Octahedron(), vertices: 6, edges: 12);
        AssertModel(WireModel.Icosahedron(), vertices: 12, edges: 30);
        AssertModel(WireModel.Star(), vertices: 8, edges: 12);
        AssertModel(WireModel.Torus(16, 8), vertices: 128, edges: 256);
        AssertModel(WireModel.Sphere(7, 14), vertices: 98, edges: (7 * 14) + (6 * 14));
    }

    // IFS: tačke padaju u prozor (oblik je uklopljen), i ima ih više kad je zvuk jači.
    [Theory]
    [InlineData(IfsKind.Fern)]
    [InlineData(IfsKind.SierpinskiTriangle)]
    [InlineData(IfsKind.SierpinskiCarpet)]
    [InlineData(IfsKind.Dragon)]
    [InlineData(IfsKind.LevyCurve)]
    [InlineData(IfsKind.Crystal)]
    public void Ifs_FitsTheWindow(IfsKind kind)
    {
        var preset = VisualizerPresets.Waves[0] with { CreateDrawer = () => new IfsDrawer(kind, 0f), Decay = 0f };
        var visualizer = new FeedbackVisualizer(preset, Width, Height);

        visualizer.Step(Wave(), Spectrum(), 0f, Frame);

        var lit = visualizer.Intensity.ToArray().Count(value => value > 0f);
        Assert.True(lit > Width * Height / 20, $"{kind}: premalo tačaka u prozoru ({lit}).");
    }

    public static TheoryData<int> AllIndexes()
    {
        var data = new TheoryData<int>();
        for (var i = 0; i < VisualizerPresets.Count; i++)
        {
            data.Add(i);
        }

        return data;
    }

    private static void AssertModel(WireModel model, int vertices, int edges)
    {
        Assert.Equal(vertices, model.Vertices.Count);
        Assert.Equal(edges, model.Edges.Count);
        Assert.All(model.Edges, edge => Assert.InRange(edge.From, 0, vertices - 1));
        Assert.All(model.Edges, edge => Assert.InRange(edge.To, 0, vertices - 1));
    }

    private static void Run(IVisualizer visualizer, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            visualizer.Step(Wave(i), Spectrum(), bass: 0.5f, Frame);
        }
    }

    private static float[] Wave(int offset = 0) =>
        [.. Enumerable.Range(0, Width).Select(i => MathF.Sin((i + offset) / 3f) * 0.5f)];

    private static float[] Spectrum() => [.. Enumerable.Range(0, 48).Select(i => 0.7f - (i * 0.01f))];
}
