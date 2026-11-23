using VukinamP.Core.Loudness;

namespace VukinamP.Playback.Normalization;

/// <summary>Ispravka glasnoće jedne pesme u dB: čiste funkcije izmerene glasnoće i podešavanja.</summary>
public static class LoudnessNormalizer
{
    /// <summary>
    /// Pojačanje u dB koje pesmu dovodi na cilj (cilj minus izmerena glasnoća), ograničeno kao u
    /// <see cref="LimitBoost"/>. Ne gleda način (<see cref="NormalizationOptions.Mode"/>): to je ispravka za
    /// <see cref="NormalizationMode.Target"/>.
    /// </summary>
    /// <returns>0 dB kad je normalizacija isključena, kad glasnoća nije izmerena i kad ne može da se izmeri (tišina).</returns>
    public static double GetGainDecibels(TrackLoudness? loudness, NormalizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.IsEnabled || loudness?.IntegratedLoudness is not { } integrated)
        {
            return 0;
        }

        return LimitBoost(options.TargetLoudness - integrated, loudness, options);
    }

    /// <summary>
    /// Pojačavanje je ograničeno na <see cref="NormalizationOptions.MaxBoost"/> i na rezervu do plafona, da vrh ×
    /// pojačanje ne pređe <see cref="NormalizationOptions.PeakCeiling"/>. Plafon samo ograničava pojačavanje: pesma čiji
    /// vrh je već iznad njega se zbog toga ne utišava. Utišavanje nije ograničeno.
    /// </summary>
    public static double LimitBoost(double gain, TrackLoudness loudness, NormalizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(loudness);
        ArgumentNullException.ThrowIfNull(options);

        if (gain <= 0)
        {
            return gain;
        }

        var limit = options.MaxBoost;
        if (loudness.SamplePeak > 0)
        {
            var headroom = options.PeakCeiling - (20 * Math.Log10(loudness.SamplePeak));
            limit = Math.Min(limit, Math.Max(0, headroom));
        }

        return Math.Min(gain, limit);
    }
}
