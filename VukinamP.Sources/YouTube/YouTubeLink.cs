using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Media;

namespace VukinamP.Sources.YouTube;

/// <summary>
/// YouTube link koji korisnik doda: video (watch, youtu.be, shorts...), plejlista (<c>list=</c>), ili oba (video
/// otvoren iz plejliste). Šta se tada dodaje određuje podešavanje <c>youtube.playlistLink</c>.
/// </summary>
public sealed class YouTubeLink
{
    private const string PlaylistQueryKey = "list";
    private const string DefaultUrlScheme = "https://";
    private const string UrlSchemeMarker = "://";
    private const int MinPlaylistIdLength = 2;
    private const int MaxPlaylistIdLength = 128;

    private YouTubeLink(Uri url, YouTubeLocation? video, string? playlistId)
    {
        Url = url;
        Video = video;
        PlaylistId = playlistId;
    }

    /// <summary>Link kako je zadat (sa šemom), za yt-dlp; plejlista se tako čita i kad je miks (<c>list=RD...</c>).</summary>
    public Uri Url { get; }

    /// <summary>Video iz linka, ili null kad je link samo plejlista.</summary>
    public YouTubeLocation? Video { get; }

    /// <summary>Id plejliste iz linka, ili null kad je link samo video.</summary>
    public string? PlaylistId { get; }

    public static bool TryParse([NotNullWhen(true)] string? text, [NotNullWhen(true)] out YouTubeLink? link)
    {
        link = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var candidate = text.Trim();
        if (!candidate.Contains(UrlSchemeMarker, StringComparison.Ordinal))
        {
            candidate = DefaultUrlScheme + candidate;
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || !YouTubeLocation.IsYouTubeHost(uri.Host))
        {
            return false;
        }

        var video = YouTubeLocation.TryParse(candidate, out var parsed) ? parsed : null;
        var playlistId = GetQueryValue(uri.Query, PlaylistQueryKey) is { } id && IsValidPlaylistId(id) ? id : null;
        if (video is null && playlistId is null)
        {
            return false;
        }

        link = new YouTubeLink(uri, video, playlistId);
        return true;
    }

    private static bool IsValidPlaylistId(string id) =>
        id.Length is >= MinPlaylistIdLength and <= MaxPlaylistIdLength
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static string? GetQueryValue(string query, string key)
    {
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0 && string.Equals(pair[..separator], key, StringComparison.Ordinal))
            {
                return Uri.UnescapeDataString(pair[(separator + 1)..]);
            }
        }

        return null;
    }
}
