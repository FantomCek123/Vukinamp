namespace VukinamP.Core.Engine;

/// <summary>
/// Kako položaj slajdera glasnoće (0–1) postaje pojačanje: kubna kriva (pola slajdera je oko −18 dB), jer uho
/// glasnoću čuje logaritamski. Jedno mesto za engine (pojačanje) i kontroler (izjednačavanje glasnoće pesama).
/// </summary>
public static class VolumeScale
{
    /// <summary>Izložilac krive: pojačanje = položaj³.</summary>
    public const double CurveExponent = 3;

    /// <summary>Pojačanje u dB za položaj slajdera; 0 dB na vrhu, −∞ kad je slajder na nuli.</summary>
    public static double ToDecibels(float level)
    {
        if (!float.IsFinite(level) || level < 0 || level > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Položaj slajdera mora biti između 0 i 1.");
        }

        return level == 0 ? double.NegativeInfinity : 20 * CurveExponent * Math.Log10(level);
    }
}
