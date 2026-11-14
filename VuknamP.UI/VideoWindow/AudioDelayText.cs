using System.Globalization;

namespace VuknamP.UI.VideoWindow;

/// <summary>Tekst kašnjenja zvuka za natpis: "Audio delay: +50 ms", "Audio delay: −120 ms", "Audio delay: 0 ms".</summary>
public static class AudioDelayText
{
    private const string Prefix = "Audio delay: ";
    private const string Unit = " ms";
    private const string Plus = "+";
    private const string Minus = "−";

    public static string Format(int milliseconds)
    {
        var sign = milliseconds switch
        {
            > 0 => Plus,
            < 0 => Minus,
            _ => string.Empty,
        };

        var magnitude = Math.Abs((long)milliseconds).ToString(CultureInfo.InvariantCulture);
        return Prefix + sign + magnitude + Unit;
    }
}
