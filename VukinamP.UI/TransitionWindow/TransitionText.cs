using System.Globalization;
using System.Text;
using VukinamP.Playback.Player;

namespace VukinamP.UI.TransitionWindow;

/// <summary>
/// Tekstovi stanja tranzicije za displej glavnog prozora i prozor "Transition properties": težine plejlisti
/// ("Rock 60% / Jazz 40%"), sat ("23/60 min", "0:23:10") i stanje sata (svira, pauzirana, čeka muziku).
/// </summary>
public static class TransitionText
{
    /// <summary>Najduže ime plejliste u kratkom prikazu; duže se skraćuje, da se vide obe plejliste u prelazu.</summary>
    public const int ShortNameLength = 12;

    public const string NoPlaylists = "No playlists";
    public const string RunningState = "Running";
    public const string PausedState = "Paused: tracks keep playing, the weights stay where they are";
    public const string WaitingState = "Waiting: the transition clock counts only while music plays";
    public const string CompleteState = "Complete: the last playlist stays at 100%";

    private const string WeightSeparator = " / ";
    private const string Ellipsis = "…";
    private const int Percent = 100;

    // Težina ispod pola procenta se ne prikazuje (plejlista je praktično van prelaza).
    private const double VisibleWeight = 0.005;

    // Do ove dužine sat je u minutima (kao LCD vreme do 99:59), a od nje u satima i minutima.
    private static readonly TimeSpan MinutesClockLimit = TimeSpan.FromMinutes(100);

    private static readonly CompositeFormat WeightFormat = CompositeFormat.Parse("{0} {1}%");
    private static readonly CompositeFormat MinutesClockFormat = CompositeFormat.Parse("{0}/{1} min");
    private static readonly CompositeFormat HoursClockFormat = CompositeFormat.Parse("{0}:{1:00}/{2}:{3:00} h");
    private static readonly CompositeFormat LongClockFormat = CompositeFormat.Parse("{0}:{1:00}:{2:00}");
    private static readonly CompositeFormat ProgressFormat = CompositeFormat.Parse("{0} / {1}");

    /// <summary>
    /// Plejliste koje se trenutno čuju, sa udelom u procentima koji zbiru daju 100 ("Rock 60% / Jazz 40%").
    /// <paramref name="maxNameLength"/> skraćuje duga imena (null: puna imena).
    /// </summary>
    public static string FormatWeights(IReadOnlyList<string> names, IReadOnlyList<double> weights, int? maxNameLength = null)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(weights);

        var count = Math.Min(names.Count, weights.Count);
        var visible = Enumerable.Range(0, count).Where(index => weights[index] >= VisibleWeight).ToList();
        if (visible.Count == 0)
        {
            return NoPlaylists;
        }

        var percents = RoundToHundred([.. visible.Select(index => weights[index])]);
        var parts = visible.Select((index, position) => string.Format(
            CultureInfo.CurrentCulture,
            WeightFormat,
            Shorten(names[index], maxNameLength),
            percents[position]));
        return string.Join(WeightSeparator, parts);
    }

    /// <summary>Težine iz snimka plejera, sa imenima plejlisti iz istog snimka.</summary>
    public static string FormatWeights(PlayerSnapshot snapshot, int? maxNameLength = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return FormatWeights(GetNames(snapshot), snapshot.Transition.Weights, maxNameLength);
    }

    /// <summary>Imena plejlisti po redosledu tranzicije.</summary>
    public static IReadOnlyList<string> GetNames(PlayerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return [.. snapshot.Playlists.Playlists.Select(playlist => playlist.Name)];
    }

    /// <summary>
    /// Kratak sat za displej glavnog prozora: "23/60 min", a za tranziciju od 100 minuta i više "1:05/2:00 h". Vreme posle
    /// kraja se prikazuje kao kraj (sat broji dalje, ali tranzicija je gotova). Sekunde se seku.
    /// </summary>
    public static string FormatShortClock(TimeSpan elapsed, TimeSpan duration)
    {
        var shown = Clamp(elapsed, duration);
        if (duration < MinutesClockLimit)
        {
            return string.Format(CultureInfo.CurrentCulture, MinutesClockFormat, (long)shown.TotalMinutes, (long)duration.TotalMinutes);
        }

        return string.Format(
            CultureInfo.CurrentCulture,
            HoursClockFormat,
            (long)shown.TotalHours,
            shown.Minutes,
            (long)duration.TotalHours,
            duration.Minutes);
    }

    /// <summary>Tačno vreme "H:MM:SS" (sekunde se seku).</summary>
    public static string FormatClock(TimeSpan value)
    {
        var shown = value < TimeSpan.Zero ? TimeSpan.Zero : value;
        return string.Format(CultureInfo.CurrentCulture, LongClockFormat, (long)shown.TotalHours, shown.Minutes, shown.Seconds);
    }

    /// <summary>Položaj u tranziciji za prozor: "0:23:10 / 1:00:00"; posle kraja kao kraj.</summary>
    public static string FormatProgress(TimeSpan elapsed, TimeSpan duration) =>
        string.Format(CultureInfo.CurrentCulture, ProgressFormat, FormatClock(Clamp(elapsed, duration)), FormatClock(duration));

    /// <summary>Stanje sata tranzicije, sa objašnjenjem kad sat stoji.</summary>
    public static string FormatState(TransitionSnapshot transition)
    {
        ArgumentNullException.ThrowIfNull(transition);

        if (transition.IsPaused)
        {
            return PausedState;
        }

        if (transition.Elapsed >= transition.Duration)
        {
            return CompleteState;
        }

        return transition.IsRunning ? RunningState : WaitingState;
    }

    /// <summary>Oznaka trenutka na osi (0 bez jedinice, ostalo "15 min", "1 h 30 min").</summary>
    public static string FormatAxis(TimeSpan value) =>
        value <= TimeSpan.Zero ? "0" : Preferences.DurationText.Format(value, CultureInfo.CurrentCulture);

    private static TimeSpan Clamp(TimeSpan elapsed, TimeSpan duration) =>
        elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed > duration ? duration : elapsed;

    private static string Shorten(string name, int? maxLength)
    {
        if (maxLength is not { } limit || name.Length <= limit)
        {
            return name;
        }

        return name[..Math.Max(1, limit - Ellipsis.Length)].TrimEnd() + Ellipsis;
    }

    // Procenti koji zbiru daju tačno 100: zaokruživanje naniže, pa ostatak ide najvećim odbačenim delovima.
    private static int[] RoundToHundred(double[] weights)
    {
        var total = weights.Sum();
        var exact = weights.Select(weight => total > 0 ? weight / total * Percent : 0).ToArray();
        var result = exact.Select(value => (int)Math.Floor(value)).ToArray();
        var remainder = Percent - result.Sum();

        foreach (var index in Enumerable.Range(0, exact.Length).OrderByDescending(index => exact[index] - result[index]).ThenBy(index => index))
        {
            if (remainder <= 0)
            {
                break;
            }

            result[index]++;
            remainder--;
        }

        return result;
    }
}
