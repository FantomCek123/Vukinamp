namespace VukinamP.Audio.Dsp;

/// <summary>
/// Pretvara položaj slajdera glasnoće (0–1) u pojačanje. Uho glasnoću čuje logaritamski, pa linearan slajder
/// skoro ceo opseg zvuči glasno; kubna kriva daje ravnomeran osećaj (pola slajdera je oko −18 dB).
/// </summary>
public static class VolumeCurve
{
    public const float MinLevel = 0f;
    public const float MaxLevel = 1f;

    private const double Exponent = Core.Engine.VolumeScale.CurveExponent;

    /// <summary>Pojačanje za dati položaj slajdera.</summary>
    public static float ToGain(float level)
    {
        Validate(level);
        return (float)Math.Pow(level, Exponent);
    }

    /// <summary>Položaj slajdera za dato pojačanje.</summary>
    public static float ToLevel(float gain)
    {
        Validate(gain);
        return (float)Math.Pow(gain, 1 / Exponent);
    }

    private static void Validate(float value)
    {
        if (!float.IsFinite(value) || value < MinLevel || value > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Vrednost mora biti između 0 i 1.");
        }
    }
}
