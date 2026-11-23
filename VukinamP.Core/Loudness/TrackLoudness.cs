namespace VukinamP.Core.Loudness;

/// <summary>
/// Izmerena glasnoća pesme po ITU-R BS.1770: integrisana glasnoća (LUFS) i najveći uzorak. Meri se jednom po fajlu,
/// unapred, i čuva se u kešu; iz nje se računa pojačanje normalizacije.
/// </summary>
public sealed record TrackLoudness
{
    /// <param name="integratedLoudness">Integrisana glasnoća u LUFS; null kad ne može da se izmeri.</param>
    /// <param name="samplePeak">Najveća apsolutna vrednost uzorka (1 = 0 dBFS).</param>
    public TrackLoudness(double? integratedLoudness, double samplePeak)
    {
        if (integratedLoudness is { } loudness && !double.IsFinite(loudness))
        {
            throw new ArgumentOutOfRangeException(nameof(integratedLoudness), loudness, "Glasnoća mora biti konačan broj.");
        }

        if (!double.IsFinite(samplePeak) || samplePeak < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(samplePeak), samplePeak, "Vrh mora biti konačan nenegativan broj.");
        }

        IntegratedLoudness = integratedLoudness;
        SamplePeak = samplePeak;
    }

    /// <summary>
    /// Integrisana glasnoća u LUFS (sa apsolutnim i relativnim pragom iz standarda); null kad ne može da se izmeri:
    /// tišina ili pesma kraća od jednog bloka (400 ms).
    /// </summary>
    public double? IntegratedLoudness { get; }

    /// <summary>Najveća apsolutna vrednost uzorka (1 = 0 dBFS), u stereo zvuku kakav se pušta.</summary>
    public double SamplePeak { get; }

    /// <summary>Da li postoji integrisana glasnoća, pa normalizacija ima od čega da računa.</summary>
    public bool IsMeasurable => IntegratedLoudness is not null;
}
