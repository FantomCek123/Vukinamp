using System.Globalization;

namespace VukinamP.UI.MainWindow;

/// <summary>Formatiranje vremena za LCD i za natpis sa nazivom pesme (čiste funkcije).</summary>
public static class LcdTime
{
    /// <summary>Do ovoliko minuta LCD prikazuje minute i sekunde; dalje sate i minute (dva mesta za minute).</summary>
    public const int MaxMinutesWithSeconds = 99;

    /// <summary>Najviše sati koje LCD može da prikaže.</summary>
    public const int MaxHours = 99;

    private const string TwoDigits = "00";
    private const string ShortDurationFormat = @"m\:ss";
    private const string LongDurationFormat = @"h\:mm\:ss";

    /// <summary>
    /// Vreme za LCD: proteklo, ili preostalo (sa minusom) kad je trajanje poznato. Sekunde se seku (ne zaokružuju),
    /// kao u Winampu. Do 99:59 su minuti i sekunde, a duže sati i minuti.
    /// </summary>
    public static LcdTimeText Format(TimeSpan position, TimeSpan? duration, LcdTimeMode mode)
    {
        var isRemaining = mode == LcdTimeMode.Remaining && duration is { } known && known > TimeSpan.Zero;
        var value = isRemaining ? duration!.Value - position : position;
        if (value < TimeSpan.Zero)
        {
            value = TimeSpan.Zero;
        }

        var totalSeconds = (long)Math.Floor(value.TotalSeconds);
        var totalMinutes = totalSeconds / 60;

        if (totalMinutes <= MaxMinutesWithSeconds)
        {
            return new LcdTimeText(isRemaining, Pair(totalMinutes) + Pair(totalSeconds % 60), IsHours: false);
        }

        var hours = Math.Min(MaxHours, totalMinutes / 60);
        return new LcdTimeText(isRemaining, Pair(hours) + Pair(totalMinutes % 60), IsHours: true);
    }

    /// <summary>Trajanje za natpis: <c>3:45</c>, a od sat vremena <c>1:02:03</c>.</summary>
    public static string FormatDuration(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            duration = TimeSpan.Zero;
        }

        var whole = TimeSpan.FromSeconds(Math.Floor(duration.TotalSeconds));
        return whole.ToString(whole.TotalHours >= 1 ? LongDurationFormat : ShortDurationFormat, CultureInfo.InvariantCulture);
    }

    private static string Pair(long value) => value.ToString(TwoDigits, CultureInfo.InvariantCulture);
}
