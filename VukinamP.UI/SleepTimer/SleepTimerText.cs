using System.Globalization;
using System.Text;
using VukinamP.Playback.Sleep;
using VukinamP.UI.Preferences;

namespace VukinamP.UI.SleepTimer;

/// <summary>Ponuđena vremena i tekstovi sleep timer-a za meni i natpis glavnog prozora.</summary>
public static class SleepTimerText
{
    public const string AfterTrackText = "after current track";

    private static readonly CompositeFormat StartedFormat = CompositeFormat.Parse("Sleep timer: {0}");
    private static readonly CompositeFormat RemainingFormat = CompositeFormat.Parse("{0} left");

    /// <summary>Vremena u meniju "Sleep timer".</summary>
    public static IReadOnlyList<TimeSpan> Presets { get; } =
    [
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(30),
        TimeSpan.FromMinutes(45),
        TimeSpan.FromHours(1),
        TimeSpan.FromMinutes(90),
        TimeSpan.FromHours(2),
    ];

    /// <summary>Naziv ponuđenog vremena ("15 min", "1 h 30 min").</summary>
    public static string FormatPreset(TimeSpan duration) => DurationText.Format(duration, CultureInfo.CurrentCulture);

    /// <summary>Natpis kad se timer uključi ("Sleep timer: 30 min", "Sleep timer: after current track").</summary>
    public static string Started(SleepTimerRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var what = request.Mode == SleepTimerMode.AfterTime ? FormatPreset(request.Duration) : AfterTrackText;
        return string.Format(CultureInfo.CurrentCulture, StartedFormat, what);
    }

    /// <summary>Natpis kad se timer isključi pre isteka.</summary>
    public const string TurnedOffText = "Sleep timer off";

    /// <summary>
    /// Stanje uključenog timer-a ("12 min left", "45 s left", "after current track"). Minuti se zaokružuju naviše, pa
    /// "1 min left" znači da je ostalo najviše minut.
    /// </summary>
    public static string Describe(SleepTimerSnapshot timer)
    {
        ArgumentNullException.ThrowIfNull(timer);

        if (timer.Mode == SleepTimerMode.AfterTrack || timer.Remaining is not { } remaining)
        {
            return AfterTrackText;
        }

        var shown = remaining >= TimeSpan.FromMinutes(1)
            ? TimeSpan.FromMinutes(Math.Ceiling(remaining.TotalMinutes))
            : TimeSpan.FromSeconds(Math.Ceiling(remaining.TotalSeconds));
        return string.Format(CultureInfo.CurrentCulture, RemainingFormat, DurationText.Format(shown, CultureInfo.CurrentCulture));
    }

    /// <summary>Broj minuta iz polja "Custom" (ceo broj u dozvoljenom opsegu), ili null.</summary>
    public static TimeSpan? ParseMinutes(string? text)
    {
        if (!int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var minutes))
        {
            return null;
        }

        var duration = TimeSpan.FromMinutes(minutes);
        return duration >= SleepTimerRequest.MinDuration && duration <= SleepTimerRequest.MaxDuration ? duration : null;
    }
}
