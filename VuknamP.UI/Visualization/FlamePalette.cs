using System.Drawing;

namespace VuknamP.UI.Visualization;

/// <summary>
/// Boje plamena po jačini piksela: crno, tamnoplavo, plavo, ljubičasto, narandžasto, krem i belo. Svež talas je beo,
/// a kako trag slabi, prelazi u narandžasto, pa u plavi dim. Tablica od 256 boja, pa je bojenje jedan pristup nizu.
/// </summary>
public static class FlamePalette
{
    private const int Steps = 256;

    private static readonly (float Intensity, Color Color)[] Stops =
    [
        (0.00f, Color.FromArgb(0, 0, 0)),
        (0.08f, Color.FromArgb(6, 5, 30)),
        (0.22f, Color.FromArgb(22, 26, 120)),
        (0.38f, Color.FromArgb(52, 66, 215)),
        (0.52f, Color.FromArgb(118, 88, 222)),
        (0.68f, Color.FromArgb(232, 142, 96)),
        (0.84f, Color.FromArgb(255, 226, 168)),
        (1.00f, Color.FromArgb(255, 255, 255)),
    ];

    private static readonly int[] Table = CreateTable();

    /// <summary>Boja (ARGB) za jačinu 0–1; van opsega se odseca.</summary>
    public static int Get(float intensity)
    {
        var index = (int)(intensity * (Steps - 1));
        return Table[Math.Clamp(index, 0, Steps - 1)];
    }

    private static int[] CreateTable()
    {
        var table = new int[Steps];
        for (var i = 0; i < Steps; i++)
        {
            var intensity = (float)i / (Steps - 1);
            var upper = 1;
            while (upper < Stops.Length - 1 && Stops[upper].Intensity < intensity)
            {
                upper++;
            }

            var (lowIntensity, low) = Stops[upper - 1];
            var (highIntensity, high) = Stops[upper];
            var t = Math.Clamp((intensity - lowIntensity) / (highIntensity - lowIntensity), 0f, 1f);
            table[i] = Color.FromArgb(
                Lerp(low.R, high.R, t),
                Lerp(low.G, high.G, t),
                Lerp(low.B, high.B, t)).ToArgb();
        }

        return table;
    }

    private static int Lerp(int from, int to, float t) => (int)MathF.Round(from + ((to - from) * t));
}
