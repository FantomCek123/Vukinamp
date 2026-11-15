using System.Drawing;

namespace VuknamP.UI.Visualization;

/// <summary>
/// Boje vizualizatora po jačini piksela (0 crno, 1 najsvetlije): prelaz kroz zadate boje, ili duga koja se polako
/// okreće (<see cref="Rainbow"/>). Tablica od 256 boja, pa je bojenje jedan pristup nizu; duga se računa ponovo u
/// <see cref="Prepare"/>.
/// </summary>
public sealed class VisualizerPalette
{
    private const int Steps = 256;

    // Duga: koliko se boja okrene u sekundi (deo kruga) i koliko se boja menja od tamnog ka svetlom.
    private const double RainbowTurnsPerSecond = 0.05;
    private const double RainbowSpread = 0.8;

    private readonly int[] _table = new int[Steps];
    private readonly bool _isRainbow;
    private readonly double _turnsPerSecond;
    private readonly double _spread;

    private VisualizerPalette(
        (float Intensity, Color Color)[] stops,
        bool isRainbow,
        double turnsPerSecond = RainbowTurnsPerSecond,
        double spread = RainbowSpread)
    {
        _isRainbow = isRainbow;
        _turnsPerSecond = turnsPerSecond;
        _spread = spread;
        if (!isRainbow)
        {
            FillGradient(stops);
        }
        else
        {
            Prepare(0);
        }
    }

    /// <summary>Plavi dim, ljubičasto, narandžasto, krem i belo (munja sa dimom).</summary>
    public static VisualizerPalette Smoke() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.08f, Color.FromArgb(6, 5, 30)),
        (0.22f, Color.FromArgb(22, 26, 120)),
        (0.38f, Color.FromArgb(52, 66, 215)),
        (0.52f, Color.FromArgb(118, 88, 222)),
        (0.68f, Color.FromArgb(232, 142, 96)),
        (0.84f, Color.FromArgb(255, 226, 168)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Tamnocrveno, crveno, narandžasto, žuto i belo.</summary>
    public static VisualizerPalette Fire() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.15f, Color.FromArgb(70, 0, 0)),
        (0.35f, Color.FromArgb(190, 25, 0)),
        (0.55f, Color.FromArgb(255, 120, 0)),
        (0.78f, Color.FromArgb(255, 215, 60)),
        (1.00f, Color.FromArgb(255, 255, 230)));

    /// <summary>Tamnozeleno, zeleno, tirkizno, ljubičasto i belo (polarna svetlost).</summary>
    public static VisualizerPalette Aurora() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.12f, Color.FromArgb(0, 30, 22)),
        (0.32f, Color.FromArgb(0, 125, 70)),
        (0.52f, Color.FromArgb(20, 220, 160)),
        (0.72f, Color.FromArgb(150, 115, 255)),
        (0.88f, Color.FromArgb(255, 200, 255)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Teget, plavo, svetloplavo i belo.</summary>
    public static VisualizerPalette Ice() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.15f, Color.FromArgb(0, 18, 58)),
        (0.40f, Color.FromArgb(0, 92, 175)),
        (0.65f, Color.FromArgb(60, 190, 255)),
        (0.85f, Color.FromArgb(190, 240, 255)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Tamnoljubičasto, ljubičasto, ružičasto i belo.</summary>
    public static VisualizerPalette Neon() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.15f, Color.FromArgb(40, 0, 60)),
        (0.40f, Color.FromArgb(160, 0, 205)),
        (0.65f, Color.FromArgb(255, 40, 160)),
        (0.85f, Color.FromArgb(255, 185, 225)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Duga koja se polako okreće; slabiji trag je tamniji i druge boje od svežeg.</summary>
    public static VisualizerPalette Rainbow() => new([], isRainbow: true);

    /// <summary>Duga koja se okreće brže i ima uži raspon boja u jednom trenutku.</summary>
    public static VisualizerPalette RainbowFast() => new([], isRainbow: true, turnsPerSecond: 0.15, spread: 0.4);

    /// <summary>Smeđe, zlatno i belo.</summary>
    public static VisualizerPalette Gold() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.18f, Color.FromArgb(45, 25, 0)),
        (0.45f, Color.FromArgb(160, 105, 10)),
        (0.70f, Color.FromArgb(240, 195, 60)),
        (0.88f, Color.FromArgb(255, 240, 170)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Tamnozeleno, otrovnozeleno, žuto i belo.</summary>
    public static VisualizerPalette Toxic() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.18f, Color.FromArgb(0, 40, 5)),
        (0.45f, Color.FromArgb(40, 170, 0)),
        (0.70f, Color.FromArgb(170, 255, 30)),
        (0.88f, Color.FromArgb(240, 255, 150)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Tamna voda, tirkizno, akva i belo.</summary>
    public static VisualizerPalette Ocean() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.18f, Color.FromArgb(0, 30, 45)),
        (0.45f, Color.FromArgb(0, 120, 140)),
        (0.70f, Color.FromArgb(40, 220, 210)),
        (0.88f, Color.FromArgb(190, 255, 245)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Ljubičasto, ciklama, narandžasto i žuto (zalazak sunca).</summary>
    public static VisualizerPalette Sunset() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.15f, Color.FromArgb(40, 0, 50)),
        (0.38f, Color.FromArgb(150, 20, 120)),
        (0.60f, Color.FromArgb(255, 80, 70)),
        (0.80f, Color.FromArgb(255, 170, 40)),
        (1.00f, Color.FromArgb(255, 245, 190)));

    /// <summary>Tamnocrveno, crveno, ružičasto i belo.</summary>
    public static VisualizerPalette Crimson() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.20f, Color.FromArgb(55, 0, 8)),
        (0.48f, Color.FromArgb(190, 10, 40)),
        (0.72f, Color.FromArgb(255, 80, 110)),
        (0.88f, Color.FromArgb(255, 190, 205)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Sivo i srebrno.</summary>
    public static VisualizerPalette Silver() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.30f, Color.FromArgb(40, 44, 52)),
        (0.65f, Color.FromArgb(150, 158, 172)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Teget, ljubičasto, cijan i belo (struja).</summary>
    public static VisualizerPalette Electric() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.15f, Color.FromArgb(10, 0, 50)),
        (0.40f, Color.FromArgb(90, 20, 200)),
        (0.62f, Color.FromArgb(40, 160, 255)),
        (0.82f, Color.FromArgb(150, 255, 255)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Ružičasto, svetloplavo i belo (bombone).</summary>
    public static VisualizerPalette Candy() => Gradient(
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.20f, Color.FromArgb(60, 10, 50)),
        (0.45f, Color.FromArgb(230, 90, 180)),
        (0.70f, Color.FromArgb(120, 200, 255)),
        (0.88f, Color.FromArgb(220, 240, 255)),
        (1.00f, Color.FromArgb(255, 255, 255)));

    /// <summary>Boja (ARGB) za jačinu 0–1; van opsega se odseca.</summary>
    public int Get(float intensity)
    {
        var index = (int)(intensity * (Steps - 1));
        return _table[Math.Clamp(index, 0, Steps - 1)];
    }

    /// <summary>Priprema boje za trenutak <paramref name="seconds"/> (menja se samo duga).</summary>
    public void Prepare(double seconds)
    {
        if (!_isRainbow)
        {
            return;
        }

        var phase = seconds * _turnsPerSecond;
        for (var i = 0; i < Steps; i++)
        {
            var intensity = (double)i / (Steps - 1);
            var hue = phase + (intensity * _spread);
            var value = Math.Min(1, intensity * 1.6);
            var saturation = intensity > 0.9 ? 1 - ((intensity - 0.9) * 8) : 1;
            _table[i] = FromHsv(hue - Math.Floor(hue), Math.Clamp(saturation, 0, 1), value);
        }
    }

    private static VisualizerPalette Gradient(params (float Intensity, Color Color)[] stops) => new(stops, isRainbow: false);

    private void FillGradient((float Intensity, Color Color)[] stops)
    {
        for (var i = 0; i < Steps; i++)
        {
            var intensity = (float)i / (Steps - 1);
            var upper = 1;
            while (upper < stops.Length - 1 && stops[upper].Intensity < intensity)
            {
                upper++;
            }

            var (lowIntensity, low) = stops[upper - 1];
            var (highIntensity, high) = stops[upper];
            var t = Math.Clamp((intensity - lowIntensity) / (highIntensity - lowIntensity), 0f, 1f);
            _table[i] = Color.FromArgb(Lerp(low.R, high.R, t), Lerp(low.G, high.G, t), Lerp(low.B, high.B, t)).ToArgb();
        }
    }

    private static int Lerp(int from, int to, float t) => (int)MathF.Round(from + ((to - from) * t));

    private static int FromHsv(double hue, double saturation, double value)
    {
        var sector = hue * 6;
        var index = (int)Math.Floor(sector) % 6;
        var fraction = sector - Math.Floor(sector);
        var p = value * (1 - saturation);
        var q = value * (1 - (fraction * saturation));
        var t = value * (1 - ((1 - fraction) * saturation));
        var (r, g, b) = index switch
        {
            0 => (value, t, p),
            1 => (q, value, p),
            2 => (p, value, t),
            3 => (p, q, value),
            4 => (t, p, value),
            _ => (value, p, q),
        };

        return Color.FromArgb(ToByte(r), ToByte(g), ToByte(b)).ToArgb();
    }

    private static int ToByte(double channel) => (int)Math.Round(Math.Clamp(channel, 0, 1) * 255);
}
