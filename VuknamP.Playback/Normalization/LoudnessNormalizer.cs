using VuknamP.Core.Loudness;

namespace VuknamP.Playback.Normalization;

/// <summary>Pojačanje normalizacije za jednu pesmu: čista funkcija izmerene glasnoće i podešavanja.</summary>
public static class LoudnessNormalizer
{
    /// <summary>
    /// Pojačanje u dB koje pesmu dovodi na cilj (cilj minus izmerena glasnoća). Pojačavanje je ograničeno na
    /// <see cref="NormalizationOptions.MaxBoost"/> i na rezervu do plafona, da vrh × pojačanje ne pređe
    /// <see cref="NormalizationOptions.PeakCeiling"/>. Plafon samo ograničava pojačavanje: pesma čiji vrh je već iznad
    /// njega se zbog toga ne utišava. Utišavanje glasne pesme nije ograničeno.
    /// </summary>
    /// <returns>0 dB kad je normalizacija isključena, kad glasnoća nije izmerena i kad ne može da se izmeri (tišina).</returns>
    public static double GetGainDecibels(TrackLoudness? loudness, NormalizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.IsEnabled || loudness?.IntegratedLoudness is not { } integrated)
        {
            return 0;
        }

        var gain = options.TargetLoudness - integrated;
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
