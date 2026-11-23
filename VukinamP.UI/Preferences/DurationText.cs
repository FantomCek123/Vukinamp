using System.Globalization;

namespace VukinamP.UI.Preferences;

/// <summary>Trajanje u čitljivom obliku za dijalog: "1 h 30 min", "45 s", "1.5 s". Delovi jednaki nuli se izostavljaju.</summary>
public static class DurationText
{
    private const string Separator = " ";
    private const string SecondsFormat = "0.###";

    public static string Format(TimeSpan value, IFormatProvider? provider = null)
    {
        provider ??= CultureInfo.CurrentCulture;

        var sign = value < TimeSpan.Zero ? "-" : string.Empty;
        var magnitude = value.Duration();
        var hours = (long)magnitude.TotalHours;
        var minutes = magnitude.Minutes;
        var seconds = magnitude.Seconds + (magnitude.Ticks % TimeSpan.TicksPerSecond / (decimal)TimeSpan.TicksPerSecond);

        var parts = new List<string>(3);
        if (hours > 0)
        {
            parts.Add(Part(hours.ToString(provider), DurationUnit.Hours));
        }

        if (minutes > 0)
        {
            parts.Add(Part(minutes.ToString(provider), DurationUnit.Minutes));
        }

        if (seconds > 0 || parts.Count == 0)
        {
            parts.Add(Part(seconds.ToString(SecondsFormat, provider), DurationUnit.Seconds));
        }

        return sign + string.Join(Separator, parts);
    }

    private static string Part(string number, DurationUnit unit) => number + Separator + unit.Symbol;
}
