using VukinamP.Playback.Transitions;

namespace VukinamP.UI.TransitionWindow;

/// <summary>
/// Podaci grafikona tranzicije: težine plejlisti u ravnomerno raspoređenim trenucima od 0 do trajanja, vrhovi
/// plejlisti i položaj oznake trenutnog vremena. Čiste funkcije, bez crtanja.
/// </summary>
public static class TransitionChartData
{
    /// <summary>Najmanje uzoraka (početak i kraj).</summary>
    public const int MinSamples = 2;

    /// <summary>
    /// Težine svih plejlisti (po redosledu skupa) u <paramref name="sampleCount"/> trenutaka od 0 do trajanja,
    /// uključujući oba kraja. Svaki uzorak ima <paramref name="playlistCount"/> težina koje zbiru daju 1.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<double>> Sample(TransitionSchedule schedule, int playlistCount, int sampleCount)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentOutOfRangeException.ThrowIfNegative(playlistCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleCount, MinSamples);

        if (playlistCount == 0)
        {
            return [];
        }

        var samples = new IReadOnlyList<double>[sampleCount];
        var last = sampleCount - 1;
        for (var index = 0; index < sampleCount; index++)
        {
            samples[index] = schedule.GetWeights(schedule.Duration * index / last, playlistCount);
        }

        return samples;
    }

    /// <summary>Vrh svake plejliste kao deo trajanja (0 je početak, 1 kraj).</summary>
    public static IReadOnlyList<double> GetPeakFractions(TransitionSchedule schedule, int playlistCount)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentOutOfRangeException.ThrowIfNegative(playlistCount);

        return [.. Enumerable.Range(0, playlistCount).Select(index => GetFraction(schedule.Curve.GetPeakTime(index, schedule.Duration, playlistCount), schedule.Duration))];
    }

    /// <summary>Položaj vremena <paramref name="elapsed"/> kao deo trajanja, ograničen na [0, 1] (posle kraja je kraj).</summary>
    public static double GetFraction(TimeSpan elapsed, TimeSpan duration) =>
        duration <= TimeSpan.Zero ? 1 : Math.Clamp(elapsed / duration, 0, 1);
}
