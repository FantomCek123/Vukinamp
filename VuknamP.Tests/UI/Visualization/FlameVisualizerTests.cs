using System.Drawing;
using VuknamP.UI.Visualization;

namespace VuknamP.Tests.UI.Visualization;

public sealed class FlameVisualizerTests
{
    private const int Width = 64;
    private const int Height = 36;
    private static readonly TimeSpan Frame = TimeSpan.FromSeconds(1.0 / 30);

    [Fact]
    public void New_IsBlack()
    {
        var flame = new FlameVisualizer(Width, Height);
        var pixels = new int[Width * Height];

        flame.Render(pixels);

        Assert.All(pixels, pixel => Assert.Equal(Color.Black.ToArgb(), pixel));
    }

    [Fact]
    public void FlatWave_LightsCenterLineWhite()
    {
        var flame = new FlameVisualizer(Width, Height);

        flame.Step(new float[Width], bass: 0, Frame);

        var center = (int)MathF.Round((Height - 1) / 2f);
        Assert.Equal(1f, At(flame, Width / 3, center));
        Assert.Equal(0f, At(flame, Width / 3, 2));
        var pixels = new int[Width * Height];
        flame.Render(pixels);
        Assert.Equal(Color.White.ToArgb(), pixels[(center * Width) + (Width / 3)]);
    }

    // Trag se širi od sredine i tamni: posle nekoliko sličica bez talasa je slabiji, a ima ga i iznad linije.
    [Fact]
    public void Trail_SpreadsAndFades()
    {
        var flame = new FlameVisualizer(Width, Height);
        flame.Step(new float[Width], bass: 1, Frame);

        for (var i = 0; i < 5; i++)
        {
            flame.Step([], bass: 1, Frame);
        }

        Assert.True(flame.Intensity.ToArray().Max() < 1f);
        Assert.True(flame.Intensity.ToArray().Sum() > 0f);

        for (var i = 0; i < 300; i++)
        {
            flame.Step([], bass: 0, Frame);
        }

        Assert.True(flame.Intensity.ToArray().Max() < 0.01f, "Bez zvuka dim nestaje.");
    }

    // Obvojnica: isti talas je najviši na četvrtini širine, a kod sredine skoro ravan.
    [Fact]
    public void Wave_IsWidestAtQuartersAndNarrowAtCenter()
    {
        var flame = new FlameVisualizer(Width, Height);
        var wave = Enumerable.Repeat(1f, Width).ToArray();

        flame.Step(wave, bass: 0, Frame);

        Assert.True(TopLitRow(flame, Width / 4) < TopLitRow(flame, Width / 2) - 5);
    }

    [Fact]
    public void Resize_ClearsAndChangesSize()
    {
        var flame = new FlameVisualizer(Width, Height);
        flame.Step(new float[Width], bass: 0, Frame);

        flame.Resize(20, 10);

        Assert.Equal(20, flame.Width);
        Assert.Equal(10, flame.Height);
        Assert.All(flame.Intensity.ToArray(), value => Assert.Equal(0f, value));
        flame.Step(new float[7], bass: 0, Frame);
        Assert.Equal(1f, At(flame, 10, 4));
    }

    [Fact]
    public void Palette_GoesFromBlackThroughBlueToWhite()
    {
        Assert.Equal(Color.Black.ToArgb(), FlamePalette.Get(0));
        Assert.Equal(Color.White.ToArgb(), FlamePalette.Get(1));
        Assert.Equal(Color.White.ToArgb(), FlamePalette.Get(2));
        Assert.Equal(Color.Black.ToArgb(), FlamePalette.Get(-1));

        var smoke = Color.FromArgb(FlamePalette.Get(0.35f));
        Assert.True(smoke.B > smoke.R && smoke.B > smoke.G, "Slab trag je plav dim.");
        var fire = Color.FromArgb(FlamePalette.Get(0.7f));
        Assert.True(fire.R > fire.B, "Jak trag je narandžast.");
    }

    private static float At(FlameVisualizer flame, int x, int y) => flame.Intensity[(y * flame.Width) + x];

    private static int TopLitRow(FlameVisualizer flame, int x)
    {
        for (var y = 0; y < flame.Height; y++)
        {
            if (At(flame, x, y) >= 1f)
            {
                return y;
            }
        }

        return flame.Height;
    }
}
