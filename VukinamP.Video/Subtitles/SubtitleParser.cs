using System.Globalization;
using System.Text;

namespace VukinamP.Video.Subtitles;

/// <summary>
/// Čita titlove iz teksta SubRip (<c>.srt</c>) i WebVTT (<c>.vtt</c>) fajla. Čitanje je tolerantno: blok bez ispravnog
/// vremena se preskače (zaglavlje <c>WEBVTT</c>, <c>NOTE</c>, <c>STYLE</c>, oštećen blok), a oznake formata
/// (<c>&lt;i&gt;</c>, <c>&lt;font …&gt;</c>, <c>{\an8}</c>) se uklanjaju, pa ostaje čist tekst.
/// </summary>
public static class SubtitleParser
{
    private const string Arrow = "-->";
    private const char TagOpen = '<';
    private const char TagClose = '>';
    private const char OverrideOpen = '{';
    private const char OverrideClose = '}';
    private const string LineSeparator = "\n";
    private const int MillisecondDigits = 3;

    private static readonly char[] TimeSeparators = [':'];
    private static readonly char[] FractionSeparators = [',', '.'];

    public static SubtitleTrack Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var cues = new List<SubtitleCue>();
        var index = 0;
        while (index < lines.Length)
        {
            var line = lines[index].Trim();
            index++;
            if (!line.Contains(Arrow, StringComparison.Ordinal) || !TryParseTiming(line, out var start, out var end))
            {
                continue;
            }

            // Tekst titla ide do praznog reda (ili do sledećeg vremena, kad prazan red nedostaje).
            var textLines = new List<string>();
            while (index < lines.Length && lines[index].Trim().Length > 0 && !IsTimingLine(lines, index))
            {
                var clean = StripTags(lines[index]).Trim();
                if (clean.Length > 0)
                {
                    textLines.Add(clean);
                }

                index++;
            }

            if (textLines.Count > 0)
            {
                cues.Add(new SubtitleCue(start, end, string.Join(LineSeparator, textLines)));
            }
        }

        return new SubtitleTrack(cues);
    }

    /// <summary>Vreme u obliku <c>hh:mm:ss,mmm</c>, <c>hh:mm:ss.mmm</c> ili <c>mm:ss.mmm</c> (WebVTT).</summary>
    public static bool TryParseTime(string text, out TimeSpan time)
    {
        ArgumentNullException.ThrowIfNull(text);

        time = TimeSpan.Zero;
        var trimmed = text.Trim();
        var fractionAt = trimmed.LastIndexOfAny(FractionSeparators);
        var whole = fractionAt < 0 ? trimmed : trimmed[..fractionAt];
        var fraction = fractionAt < 0 ? string.Empty : trimmed[(fractionAt + 1)..];

        var parts = whole.Split(TimeSeparators);
        if (parts.Length is < 2 or > 3)
        {
            return false;
        }

        long totalSeconds = 0;
        foreach (var part in parts)
        {
            if (part.Length == 0 || !int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            {
                return false;
            }

            totalSeconds = (totalSeconds * 60) + value;
        }

        var milliseconds = 0;
        if (fraction.Length > 0)
        {
            // Manje od tri cifre su desetinke ili stotinke ("1,5" je 500 ms); više od tri se odseca.
            var digits = fraction.Length > MillisecondDigits ? fraction[..MillisecondDigits] : fraction.PadRight(MillisecondDigits, '0');
            if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out milliseconds))
            {
                return false;
            }
        }

        time = TimeSpan.FromSeconds(totalSeconds) + TimeSpan.FromMilliseconds(milliseconds);
        return true;
    }

    /// <summary>Uklanja oznake formata: HTML (<c>&lt;i&gt;</c>, <c>&lt;/font&gt;</c>, WebVTT <c>&lt;c.x&gt;</c>) i ASS (<c>{\an8}</c>).</summary>
    public static string StripTags(string line)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (line.IndexOfAny([TagOpen, OverrideOpen]) < 0)
        {
            return line;
        }

        var builder = new StringBuilder(line.Length);
        var index = 0;
        while (index < line.Length)
        {
            var character = line[index];
            var close = character switch
            {
                TagOpen => TagClose,
                OverrideOpen => OverrideClose,
                _ => '\0',
            };

            var end = close == '\0' ? -1 : line.IndexOf(close, index + 1);
            if (end > index)
            {
                index = end + 1;
                continue;
            }

            builder.Append(character);
            index++;
        }

        return builder.ToString();
    }

    private static bool IsTimingLine(string[] lines, int index)
    {
        var line = lines[index];
        if (line.Contains(Arrow, StringComparison.Ordinal) && TryParseTiming(line.Trim(), out _, out _))
        {
            return true;
        }

        // Redni broj SubRip bloka, odmah iza koga je vreme (prazan red je izostavljen).
        return index + 1 < lines.Length
            && int.TryParse(line.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _)
            && lines[index + 1].Contains(Arrow, StringComparison.Ordinal)
            && TryParseTiming(lines[index + 1].Trim(), out _, out _);
    }

    // "00:00:01,000 --> 00:00:04,000" i WebVTT podešavanja iza kraja ("… align:start position:10%").
    private static bool TryParseTiming(string line, out TimeSpan start, out TimeSpan end)
    {
        start = TimeSpan.Zero;
        end = TimeSpan.Zero;

        var arrowAt = line.IndexOf(Arrow, StringComparison.Ordinal);
        if (arrowAt < 0)
        {
            return false;
        }

        var left = line[..arrowAt].Trim();
        var right = line[(arrowAt + Arrow.Length)..].Trim();
        var space = right.IndexOfAny([' ', '\t']);
        if (space >= 0)
        {
            right = right[..space];
        }

        return TryParseTime(left, out start) && TryParseTime(right, out end);
    }
}
