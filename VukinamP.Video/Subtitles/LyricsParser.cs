using System.Globalization;
using System.Text.RegularExpressions;

namespace VukinamP.Video.Subtitles;

/// <summary>
/// Tekst pesme sa vremenom (LRC): <c>[01:23.45]stih</c>, više vremena ispred istog stiha, oznake
/// (<c>[ar:…]</c>, <c>[ti:…]</c>) i pomak <c>[offset:+500]</c> (pozitivan: stihovi ranije). Stih traje do sledećeg;
/// prazan red završava prethodni stih (instrumentalni deo).
/// </summary>
public static partial class LyricsParser
{
    /// <summary>Koliko traje poslednji stih (posle njega nema sledećeg).</summary>
    public static readonly TimeSpan LastLineDuration = TimeSpan.FromSeconds(6);

    public static SubtitleTrack Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var offset = TimeSpan.Zero;
        var lines = new List<(TimeSpan Start, string Text)>();
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r').Trim();
            var offsetMatch = OffsetTag().Match(line);
            if (offsetMatch.Success)
            {
                offset = TimeSpan.FromMilliseconds(int.Parse(offsetMatch.Groups["value"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
                continue;
            }

            var times = new List<TimeSpan>();
            var position = 0;
            Match match;
            while ((match = TimeTag().Match(line, position)).Success && match.Index == position)
            {
                times.Add(ParseTime(match));
                position = match.Index + match.Length;
            }

            if (times.Count == 0)
            {
                continue;
            }

            var lyric = SubtitleParser.StripTags(line[position..]).Trim();
            lines.AddRange(times.Select(time => (time, lyric)));
        }

        lines.Sort((left, right) => left.Start.CompareTo(right.Start));

        var cues = new List<SubtitleCue>(lines.Count);
        for (var index = 0; index < lines.Count; index++)
        {
            var (start, lyric) = lines[index];
            var end = index + 1 < lines.Count ? lines[index + 1].Start : start + LastLineDuration;
            var shiftedStart = start - offset;
            var shiftedEnd = end - offset;
            if (lyric.Length > 0 && shiftedEnd > TimeSpan.Zero)
            {
                cues.Add(new SubtitleCue(shiftedStart < TimeSpan.Zero ? TimeSpan.Zero : shiftedStart, shiftedEnd, lyric));
            }
        }

        return new SubtitleTrack(cues);
    }

    private static TimeSpan ParseTime(Match match)
    {
        var minutes = int.Parse(match.Groups["m"].Value, NumberStyles.None, CultureInfo.InvariantCulture);
        var seconds = int.Parse(match.Groups["s"].Value, NumberStyles.None, CultureInfo.InvariantCulture);
        var fraction = match.Groups["f"].Value;
        var milliseconds = fraction.Length == 0
            ? 0
            : int.Parse(fraction.PadRight(3, '0')[..3], NumberStyles.None, CultureInfo.InvariantCulture);
        return new TimeSpan(0, 0, minutes, seconds, milliseconds);
    }

    // [mm:ss], [mm:ss.xx], [mm:ss.xxx], [mm:ss:xx]
    [GeneratedRegex(@"\[(?<m>\d{1,3}):(?<s>\d{1,2})(?:[.:](?<f>\d{1,3}))?\]")]
    private static partial Regex TimeTag();

    [GeneratedRegex(@"^\[offset:\s*(?<value>[+-]?\d+)\s*\]$", RegexOptions.IgnoreCase)]
    private static partial Regex OffsetTag();
}
