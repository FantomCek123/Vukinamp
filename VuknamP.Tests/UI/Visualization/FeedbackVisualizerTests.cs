using System.Drawing;
using VuknamP.UI.Visualization;

namespace VuknamP.Tests.UI.Visualization;

public sealed class FeedbackVisualizerTests
{
    private const int Width = 64;
    private const int Height = 36;
    private static readonly TimeSpan Frame = TimeSpan.FromSeconds(1.0 / 30);
    private static readonly VisualizerPreset Smoke = VisualizerPresets.Get(VisualizerKind.SmokeAndLightning);

    [Fact]
    public void New_IsBlack()
    {
        var visualizer = new FeedbackVisualizer(Smoke, Width, Height);
        var pixels = new int[Width * Height];

        visualizer.Render(pixels);

        Assert.All(pixels, pixel => Assert.Equal(Color.Black.ToArgb(), pixel));
    }

    [Fact]
    public void FlatWave_LightsCenterLineWhite()
    {
        var visualizer = new FeedbackVisualizer(Smoke, Width, Height);

        visualizer.Step(new float[Width], [], bass: 0, Frame);

        var center = (int)MathF.Round((Height - 1) / 2f);
        Assert.Equal(1f, At(visualizer, Width / 3, center));
        Assert.Equal(0f, At(visualizer, Width / 3, 2));
        var pixels = new int[Width * Height];
        visualizer.Render(pixels);
        Assert.Equal(Color.White.ToArgb(), pixels[(center * Width) + (Width / 3)]);
    }

    // Trag se širi od sredine i tamni: posle nekoliko sličica bez zvuka je slabiji, a posle dužeg vremena nestane.
    [Fact]
    public void Trail_SpreadsAndFades()
    {
        var visualizer = new FeedbackVisualizer(Smoke, Width, Height);
        visualizer.Step(new float[Width], [], bass: 1, Frame);

        for (var i = 0; i < 5; i++)
        {
            visualizer.Step([], [], bass: 1, Frame);
        }

        Assert.True(visualizer.Intensity.ToArray().Max() < 1f);
        Assert.True(visualizer.Intensity.ToArray().Sum() > 0f);

        for (var i = 0; i < 300; i++)
        {
            visualizer.Step([], [], bass: 0, Frame);
        }

        Assert.True(visualizer.Intensity.ToArray().Max() < 0.01f, "Bez zvuka slika nestaje.");
    }

    // Obvojnica: isti talas je najviši na četvrtini širine, a kod sredine skoro ravan.
    [Fact]
    public void HorizontalWave_IsWidestAtQuartersAndNarrowAtCenter()
    {
        var visualizer = new FeedbackVisualizer(Smoke, Width, Height);

        visualizer.Step(Enumerable.Repeat(1f, Width).ToArray(), [], bass: 0, Frame);

        Assert.True(TopLitRow(visualizer, Width / 4) < TopLitRow(visualizer, Width / 2) - 5);
    }

    // Svaki vizualizator nešto nacrta od zvuka i ostaje u opsegu 0–1.
    [Theory]
    [MemberData(nameof(AllKinds))]
    public void EveryPreset_DrawsSoundWithinRange(VisualizerKind kind)
    {
        var visualizer = new FeedbackVisualizer(VisualizerPresets.Get(kind), Width, Height);
        var wave = Enumerable.Range(0, Width).Select(i => MathF.Sin(i / 3f) * 0.5f).ToArray();
        var spectrum = Enumerable.Repeat(0.6f, 48).ToArray();

        for (var i = 0; i < 10; i++)
        {
            visualizer.Step(wave, spectrum, bass: 0.5f, Frame);
        }

        var intensity = visualizer.Intensity.ToArray();
        Assert.True(intensity.Max() >= 1f, $"{kind} ne crta ništa.");
        Assert.All(intensity, value => Assert.InRange(value, 0f, 1f));
        var pixels = new int[Width * Height];
        visualizer.Render(pixels);
        Assert.Contains(pixels, pixel => pixel != Color.Black.ToArgb());
    }

    [Fact]
    public void Resize_ClearsAndChangesSize_AndCopyNeedsSameSize()
    {
        var visualizer = new FeedbackVisualizer(Smoke, Width, Height);
        visualizer.Step(new float[Width], [], bass: 0, Frame);
        var copy = new FeedbackVisualizer(VisualizerPresets.Get(VisualizerKind.Aurora), Width, Height);
        copy.CopyFrom(visualizer);
        Assert.Equal(visualizer.Intensity.ToArray(), copy.Intensity.ToArray());

        visualizer.Resize(20, 10);

        Assert.Equal(20, visualizer.Width);
        Assert.All(visualizer.Intensity.ToArray(), value => Assert.Equal(0f, value));
        copy.CopyFrom(visualizer);
        Assert.True(copy.Intensity.ToArray().Max() > 0f, "Slika druge veličine se ne preuzima.");
    }

    [Fact]
    public void Palettes_GoFromBlackToBright()
    {
        foreach (var preset in VisualizerPresets.All)
        {
            var palette = preset.CreatePalette();
            palette.Prepare(12.5);
            Assert.Equal(Color.Black.ToArgb(), palette.Get(0));
            Assert.Equal(Color.Black.ToArgb(), palette.Get(-1));
            var bright = Color.FromArgb(palette.Get(1));
            Assert.True(bright.GetBrightness() > 0.5f, $"{preset.Name}: najjači trag nije svetao.");
        }

        var smoke = Color.FromArgb(VisualizerPalette.Smoke().Get(0.35f));
        Assert.True(smoke.B > smoke.R && smoke.B > smoke.G, "Slab trag dima je plav.");
    }

    // Duga se okreće: ista jačina posle nekoliko sekundi ima drugu boju.
    [Fact]
    public void Rainbow_TurnsOverTime()
    {
        var palette = VisualizerPalette.Rainbow();
        palette.Prepare(0);
        var before = palette.Get(0.5f);

        palette.Prepare(5);

        Assert.NotEqual(before, palette.Get(0.5f));
    }

    public static TheoryData<VisualizerKind> AllKinds()
    {
        var data = new TheoryData<VisualizerKind>();
        foreach (var kind in Enum.GetValues<VisualizerKind>())
        {
            data.Add(kind);
        }

        return data;
    }

    private static float At(FeedbackVisualizer visualizer, int x, int y) => visualizer.Intensity[(y * visualizer.Width) + x];

    private static int TopLitRow(FeedbackVisualizer visualizer, int x)
    {
        for (var y = 0; y < visualizer.Height; y++)
        {
            if (At(visualizer, x, y) >= 1f)
            {
                return y;
            }
        }

        return visualizer.Height;
    }
}
