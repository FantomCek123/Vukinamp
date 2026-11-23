using VukinamP.UI.Settings;
using VukinamP.UI.Visualization;

namespace VukinamP.Tests.UI.Visualization;

public sealed class VisualizationRasterizerTests
{
    private const int Width = 76;
    private const int Height = 16;

    private static readonly VisualizationPalette Palette = VisualizationPalette.Classic;
    private static readonly int Background = Palette.Background.ToArgb();
    private static readonly int Dots = Palette.Dots.ToArgb();
    private static readonly int Peak = Palette.Peak.ToArgb();

    [Fact]
    public void BandCount_Is19ThickOr76Thin()
    {
        Assert.Equal(19, VisualizationRasterizer.GetBandCount(SpectrumBandStyle.Thick, Width));
        Assert.Equal(76, VisualizationRasterizer.GetBandCount(SpectrumBandStyle.Thin, Width));
    }

    [Fact]
    public void Background_HasDotsInEveryOtherRowAndColumn()
    {
        var pixels = Render(VisualizationFrame.Spectrum(SpectrumBandStyle.Thick, new byte[19], new byte[19]));

        Assert.Equal(Background, At(pixels, 0, 0));
        Assert.Equal(Background, At(pixels, 1, 0));
        Assert.Equal(Background, At(pixels, 0, 1));
        Assert.Equal(Dots, At(pixels, 1, 1));
        Assert.Equal(Dots, At(pixels, 3, 15));
    }

    // Stubić od 4 piksela zauzima donja četiri reda, svaki u boji svog reda; razmak posle 3 piksela ostaje pozadina.
    [Fact]
    public void ThickBar_IsColoredByRowAndLeavesGap()
    {
        var heights = new byte[19];
        heights[1] = 4;

        var pixels = Render(VisualizationFrame.Spectrum(SpectrumBandStyle.Thick, heights, new byte[19]));

        for (var y = 12; y < Height; y++)
        {
            for (var x = 4; x < 7; x++)
            {
                Assert.Equal(Palette.Spectrum[y].ToArgb(), At(pixels, x, y));
            }
        }

        Assert.Equal(Background, At(pixels, 4, 11));
        Assert.NotEqual(Palette.Spectrum[15].ToArgb(), At(pixels, 7, 15));
        Assert.NotEqual(Palette.Spectrum[15].ToArgb(), At(pixels, 3, 15));
    }

    [Fact]
    public void FullBar_StartsWithTopColor()
    {
        var heights = new byte[19];
        heights[0] = Height;

        var pixels = Render(VisualizationFrame.Spectrum(SpectrumBandStyle.Thick, heights, new byte[19]));

        Assert.Equal(Palette.Spectrum[0].ToArgb(), At(pixels, 0, 0));
    }

    [Fact]
    public void Peak_IsDrawnAboveBar()
    {
        var heights = new byte[19];
        var peaks = new byte[19];
        heights[0] = 2;
        peaks[0] = 6;

        var pixels = Render(VisualizationFrame.Spectrum(SpectrumBandStyle.Thick, heights, peaks));

        Assert.Equal(Peak, At(pixels, 0, 10));
        Assert.Equal(Peak, At(pixels, 2, 10));
        Assert.Equal(Background, At(pixels, 0, 12));
    }

    [Fact]
    public void ThinBars_UseOnePixelEach()
    {
        var heights = new byte[76];
        heights[5] = 1;

        var pixels = Render(VisualizationFrame.Spectrum(SpectrumBandStyle.Thin, heights, new byte[76]));

        Assert.Equal(Palette.Spectrum[15].ToArgb(), At(pixels, 5, 15));
        Assert.NotEqual(Palette.Spectrum[15].ToArgb(), At(pixels, 4, 15));
        Assert.NotEqual(Palette.Spectrum[15].ToArgb(), At(pixels, 6, 15));
    }

    // Skok sa reda 2 na red 12 se spaja uspravnom crtom, pa linija nema rupa.
    [Fact]
    public void Oscilloscope_ConnectsColumns()
    {
        var rows = Enumerable.Repeat((byte)7, Width).ToArray();
        rows[10] = 2;
        rows[11] = 12;

        var pixels = Render(VisualizationFrame.Oscilloscope(rows));

        Assert.Equal(Palette.Oscilloscope[0].ToArgb(), At(pixels, 0, 7));
        for (var y = 2; y <= 12; y++)
        {
            Assert.NotEqual(Background, At(pixels, 11, y));
        }

        // Red 2 je daleko od sredine (7,5), pa je tamniji: (7,5 − 2) / 8,5 · 5 = 3,2 → boja 3.
        Assert.Equal(Palette.Oscilloscope[3].ToArgb(), At(pixels, 10, 2));
    }

    [Fact]
    public void SilentOscilloscope_DrawsOnlyBackground()
    {
        var pixels = Render(VisualizationFrame.Oscilloscope([]));

        Assert.All(pixels, pixel => Assert.True(pixel == Background || pixel == Dots));
    }

    [Fact]
    public void Frames_AreEqualByContent()
    {
        var first = VisualizationFrame.Spectrum(SpectrumBandStyle.Thick, [1, 2, 3], [4, 5, 6]);
        var same = VisualizationFrame.Spectrum(SpectrumBandStyle.Thick, [1, 2, 3], [4, 5, 6]);
        var other = VisualizationFrame.Spectrum(SpectrumBandStyle.Thick, [1, 2, 4], [4, 5, 6]);

        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, other);
        Assert.NotEqual(first, VisualizationFrame.Oscilloscope([1, 2, 3]));
    }

    private static int[] Render(VisualizationFrame frame)
    {
        var pixels = new int[Width * Height];
        VisualizationRasterizer.Render(frame, Palette, pixels, Width, Height);
        return pixels;
    }

    private static int At(int[] pixels, int x, int y) => pixels[(y * Width) + x];
}
