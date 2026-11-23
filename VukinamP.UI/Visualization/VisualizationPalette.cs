using System.Drawing;

namespace VukinamP.UI.Visualization;

/// <summary>
/// Boje displeja vizuelizacije, po rasporedu Winamp fajla <c>viscolor.txt</c> (24 boje): pozadina, tačkice
/// pozadine, 16 boja spektra (red po red, od vrha ka dnu), 5 boja osciloskopa (od sredine ka ivici) i boja vrhova.
/// Klasičan skin (<c>.wsz</c>) kasnije daje svoju paletu iz tog fajla.
/// </summary>
public sealed record VisualizationPalette
{
    public const int SpectrumColorCount = 16;

    public const int OscilloscopeColorCount = 5;

    public required Color Background { get; init; }

    public required Color Dots { get; init; }

    /// <summary>Boja svakog reda spektra, od vrha (najglasnije) ka dnu; tačno <see cref="SpectrumColorCount"/>.</summary>
    public required IReadOnlyList<Color> Spectrum { get; init; }

    /// <summary>Boje osciloskopa po udaljenosti od sredine; tačno <see cref="OscilloscopeColorCount"/>.</summary>
    public required IReadOnlyList<Color> Oscilloscope { get; init; }

    public required Color Peak { get; init; }

    /// <summary>Boje klasičnog Winamp izgleda (crvena gore, preko narandžaste i žute, do zelene dole).</summary>
    public static VisualizationPalette Classic { get; } = new()
    {
        Background = Color.FromArgb(0, 0, 0),
        Dots = Color.FromArgb(24, 33, 41),
        Spectrum =
        [
            Color.FromArgb(239, 49, 16),
            Color.FromArgb(206, 41, 16),
            Color.FromArgb(214, 90, 0),
            Color.FromArgb(214, 102, 0),
            Color.FromArgb(214, 115, 0),
            Color.FromArgb(198, 123, 8),
            Color.FromArgb(222, 165, 24),
            Color.FromArgb(214, 181, 33),
            Color.FromArgb(189, 222, 41),
            Color.FromArgb(148, 222, 33),
            Color.FromArgb(41, 206, 16),
            Color.FromArgb(50, 190, 16),
            Color.FromArgb(57, 181, 16),
            Color.FromArgb(49, 156, 8),
            Color.FromArgb(41, 148, 0),
            Color.FromArgb(24, 132, 8),
        ],
        Oscilloscope =
        [
            Color.FromArgb(255, 255, 255),
            Color.FromArgb(214, 214, 222),
            Color.FromArgb(181, 189, 189),
            Color.FromArgb(160, 170, 175),
            Color.FromArgb(148, 156, 165),
        ],
        Peak = Color.FromArgb(150, 150, 150),
    };
}
