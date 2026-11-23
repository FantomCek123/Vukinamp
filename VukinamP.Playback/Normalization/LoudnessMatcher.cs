using VukinamP.Core.Engine;
using VukinamP.Core.Loudness;

namespace VukinamP.Playback.Normalization;

/// <summary>
/// Izjednačavanje glasnoće pesama uz slajder glasnoće (zahtev korisnika posle koraka 34; čiste funkcije).
/// </summary>
/// <remarks>
/// <para>
/// Ispravka ne sme da oduzme deo opsega slajdera: na vrhu (100%) svaka pesma svira svojom punom jačinom, a na dnu je
/// tišina, kao bez ispravke. Zato je ukupno pojačanje pesme stepen glavnog: u dB, <c>ukupno = γ × glavno(slajder)</c>,
/// a pesma dobija razliku, <c>(γ − 1) × glavno(slajder)</c>. Izložilac γ se bira jednom, kad se zna glasnoća pesme,
/// tako da je ispravka tačna na položaju slajdera u tom trenutku. Pojačana pesma (γ &lt; 1) zato na pomeranje
/// slajdera nagore raste srazmerno sporije i stiže do vrha zajedno sa ostalima; stišana (γ &gt; 1) raste brže.
/// </para>
/// <para>
/// Na samom vrhu ispravke nema (nema rezerve za pojačanje, a stišavanje bi oduzelo jačinu); zato izjednačavanje deluje
/// kad slajder nije do kraja, a jačinu daje pojačalo.
/// </para>
/// </remarks>
public static class LoudnessMatcher
{
    /// <summary>Najmanji izložilac: pojačana pesma i dalje osetno reaguje na slajder.</summary>
    public const double MinExponent = 0.25;

    /// <summary>Najveći izložilac: stišana pesma ne postaje neupotrebljivo tiha na sredini slajdera.</summary>
    public const double MaxExponent = 4;

    /// <summary>Granice pojačanja pesme koje engine prihvata, u dB.</summary>
    public const double MinGainDecibels = -60;

    public const double MaxGainDecibels = 30;

    /// <summary>Slajder bliži vrhu od ovoga (u dB glavnog pojačanja) nema prostora za ispravku.</summary>
    private const double TopMargin = -0.1;

    /// <summary>
    /// Izložilac γ za pesmu glasnoće <paramref name="loudness"/> kad je slajder na <paramref name="volume"/>: ispravka
    /// je tačna na tom položaju. 1 (bez ispravke) kad je normalizacija isključena, glasnoća nepoznata, slajder na vrhu
    /// ili na nuli, ili (izjednačavanje sa prethodnom) kad prethodne nema.
    /// </summary>
    /// <param name="reference">Pesma sa kojom se izjednačava (prethodna, kako se čula); za cilj se ne koristi.</param>
    public static double GetExponent(TrackLoudness? loudness, LoudnessReference? reference, float volume, NormalizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.IsEnabled || loudness?.IntegratedLoudness is not { } integrated)
        {
            return 1;
        }

        var master = VolumeScale.ToDecibels(volume);
        if (!double.IsFinite(master) || master > TopMargin)
        {
            return 1;
        }

        double correction;
        if (options.Mode == NormalizationMode.Target)
        {
            correction = options.TargetLoudness - integrated;
        }
        else if (reference is not null)
        {
            // Da se čuje kao prethodna na ovom položaju: L + γ·m = Lp + γp·m.
            correction = reference.Loudness - integrated + ((reference.Exponent - 1) * master);
        }
        else
        {
            return 1;
        }

        correction = LoudnessNormalizer.LimitBoost(correction, loudness, options);
        return Math.Clamp(1 + (correction / master), MinExponent, MaxExponent);
    }

    /// <summary>Pojačanje pesme u dB za izložilac <paramref name="exponent"/> i položaj slajdera: (γ − 1) × glavno.</summary>
    public static double GetGainDecibels(double exponent, float volume)
    {
        if (exponent == 1)
        {
            return 0;
        }

        var gain = (exponent - 1) * VolumeScale.ToDecibels(volume);
        return Math.Clamp(gain, MinGainDecibels, MaxGainDecibels);
    }
}
