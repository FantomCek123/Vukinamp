using VukinamP.UI.Settings;

namespace VukinamP.UI.Visualization;

/// <summary>
/// Pretvara sličicu vizuelizacije u piksele displeja (ARGB, red po red, od gornjeg levog ugla), kao Winamp: pozadina
/// sa tačkicama u svakom drugom redu i koloni, stubići spektra obojeni po redovima (boja zavisi od visine, ne od
/// stubića), sivi vrhovi i osciloskop kao linija. Skin posle crta te piksele uvećane, bez zamućenja.
/// </summary>
public static class VisualizationRasterizer
{
    /// <summary>Debeli stubić: 3 piksela i 1 piksel razmaka (19 stubića na 76 piksela).</summary>
    public const int ThickBandWidth = 3;

    public const int ThickBandStep = 4;

    /// <summary>Koliko stubića staje na displej date širine.</summary>
    public static int GetBandCount(SpectrumBandStyle style, int width) =>
        style == SpectrumBandStyle.Thick ? Math.Max(1, width / ThickBandStep) : Math.Max(1, width);

    public static void Render(VisualizationFrame? frame, VisualizationPalette palette, Span<int> pixels, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (pixels.Length < width * height)
        {
            throw new ArgumentException("Premalo mesta za piksele displeja.", nameof(pixels));
        }

        var background = palette.Background.ToArgb();
        var dots = palette.Dots.ToArgb();
        for (var y = 0; y < height; y++)
        {
            var row = pixels.Slice(y * width, width);
            for (var x = 0; x < width; x++)
            {
                row[x] = (x & 1) == 1 && (y & 1) == 1 ? dots : background;
            }
        }

        if (frame is null)
        {
            return;
        }

        if (frame.Mode == VisualizationMode.Spectrum)
        {
            RenderSpectrum(frame, palette, pixels, width, height);
        }
        else
        {
            RenderOscilloscope(frame, palette, pixels, width, height);
        }
    }

    private static void RenderSpectrum(VisualizationFrame frame, VisualizationPalette palette, Span<int> pixels, int width, int height)
    {
        var thick = frame.Bands == SpectrumBandStyle.Thick;
        var bandWidth = thick ? ThickBandWidth : 1;
        var step = thick ? ThickBandStep : 1;
        var peak = palette.Peak.ToArgb();
        var levels = frame.Levels;
        var peaks = frame.Peaks;

        for (var band = 0; band < levels.Length; band++)
        {
            var left = band * step;
            if (left >= width)
            {
                break;
            }

            var right = Math.Min(left + bandWidth, width);
            var top = height - Math.Min((int)levels[band], height);
            for (var y = top; y < height; y++)
            {
                var color = palette.Spectrum[y * VisualizationPalette.SpectrumColorCount / height].ToArgb();
                pixels.Slice((y * width) + left, right - left).Fill(color);
            }

            if (peaks[band] > 0)
            {
                var y = height - Math.Min((int)peaks[band], height);
                pixels.Slice((y * width) + left, right - left).Fill(peak);
            }
        }
    }

    // Linija: svaka kolona se spaja sa prethodnom uspravnom crtom, pa nagli skokovi ne ostavljaju rupe.
    private static void RenderOscilloscope(VisualizationFrame frame, VisualizationPalette palette, Span<int> pixels, int width, int height)
    {
        var rows = frame.Levels;
        var center = (height - 1) / 2.0;
        var columns = Math.Min(rows.Length, width);

        for (var x = 0; x < columns; x++)
        {
            var y = Math.Min((int)rows[x], height - 1);
            var previous = x == 0 ? y : Math.Min((int)rows[x - 1], height - 1);
            var from = Math.Min(y, previous);
            var to = Math.Max(y, previous);

            for (var row = from; row <= to; row++)
            {
                var distance = Math.Abs(row - center) / (center + 1);
                var index = Math.Min((int)(distance * VisualizationPalette.OscilloscopeColorCount), VisualizationPalette.OscilloscopeColorCount - 1);
                pixels[(row * width) + x] = palette.Oscilloscope[index].ToArgb();
            }
        }
    }
}
