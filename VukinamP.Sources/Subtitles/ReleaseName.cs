using System.Globalization;
using System.Text.RegularExpressions;

namespace VukinamP.Sources.Subtitles;

/// <summary>
/// Naziv, godina, sezona i epizoda iz imena video fajla (<c>Breaking.Bad.S02E03.720p.mkv</c>,
/// <c>Inception (2010) 1080p BluRay.mp4</c>), za pretragu titlova po nazivu.
/// </summary>
public static partial class ReleaseName
{
    public static ReleaseInfo Parse(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);

        var name = Path.GetFileNameWithoutExtension(fileName);
        var text = Separators().Replace(name, " ");

        int? season = null;
        int? episode = null;
        var end = text.Length;
        var episodeMatch = EpisodeMark().Match(text);
        if (episodeMatch.Success)
        {
            season = ParseNumber(episodeMatch.Groups["season"].Value);
            episode = ParseNumber(episodeMatch.Groups["episode"].Value);
            end = episodeMatch.Index;
        }

        int? year = null;
        var yearMatch = YearMark().Match(text[..end]);
        if (yearMatch.Success && yearMatch.Index > 0)
        {
            year = ParseNumber(yearMatch.Groups["year"].Value);
            end = yearMatch.Index;
        }

        var tagMatch = ReleaseTag().Match(text[..end]);
        if (tagMatch.Success && tagMatch.Index > 0)
        {
            end = tagMatch.Index;
        }

        var title = Spaces().Replace(text[..end], " ").Trim(' ', '-', '[', '(', ']', ')');
        return new ReleaseInfo(title.Length > 0 ? title : name.Trim(), year, season, episode);
    }

    private static int ParseNumber(string value) => int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"[._]+")]
    private static partial Regex Separators();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();

    // S02E03, s2e3, 2x03 (sezona do dve cifre, epizoda do tri).
    [GeneratedRegex(@"\b(?:[Ss](?<season>\d{1,2})\s?[Ee](?<episode>\d{1,3})|(?<season>\d{1,2})[xX](?<episode>\d{2,3}))\b")]
    private static partial Regex EpisodeMark();

    [GeneratedRegex(@"[\(\[]?\b(?<year>(?:19|20)\d{2})\b[\)\]]?")]
    private static partial Regex YearMark();

    [GeneratedRegex(
        @"\b(?:2160p|1080p|1080i|720p|576p|480p|4k|uhd|bluray|blu-ray|brrip|bdrip|webrip|web-dl|webdl|web|hdtv|hdrip|dvdrip|dvdscr|xvid|divx|x264|x265|h264|h265|hevc|aac|ac3|dts|proper|repack|extended|unrated|remastered|multi|subbed)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex ReleaseTag();
}
