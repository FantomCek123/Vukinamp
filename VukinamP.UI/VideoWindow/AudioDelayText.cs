using System.Globalization;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Tekst kašnjenja za natpis: "Audio delay: +50 ms", "Audio delay: −120 ms", "Audio delay: 0 ms"; isto za titlove
/// ("Subtitle delay: +100 ms").
/// </summary>
public static class AudioDelayText
{
    private const string Prefix = "Audio delay: ";
    private const string SubtitlePrefix = "Subtitle delay: ";
    private const string Unit = " ms";
    private const string Plus = "+";
    private const string Minus = "−";

    public static string Format(int milliseconds) => Format(Prefix, milliseconds);

    public static string FormatSubtitle(int milliseconds) => Format(SubtitlePrefix, milliseconds);

    private static string Format(string prefix, int milliseconds)
    {
        var sign = milliseconds switch
        {
            > 0 => Plus,
            < 0 => Minus,
            _ => string.Empty,
        };

        var magnitude = Math.Abs((long)milliseconds).ToString(CultureInfo.InvariantCulture);
        return prefix + sign + magnitude + Unit;
    }
}
