using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Tracks;

namespace VukinamP.Core.Media;

/// <summary>YouTube video, identifikovan samo po VideoId-u (nikad po privremenom linku za stream).</summary>
public sealed class YouTubeLocation : MediaLocation
{
    public const string Scheme = "yt";

    public const int VideoIdLength = 11;

    private const string WatchUrlPrefix = "https://www.youtube.com/watch?v=";
    private const string DefaultUrlScheme = "https://";
    private const string UrlSchemeMarker = "://";
    private const string WatchPath = "watch";
    private const string VideoIdQueryKey = "v";
    private const char QuerySeparator = '&';
    private const char QueryKeyValueSeparator = '=';
    private const char PathSeparator = '/';
    private const char QueryStart = '?';

    private static readonly HashSet<string> FullHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com",
        "www.youtube.com",
        "m.youtube.com",
        "music.youtube.com",
        "youtube-nocookie.com",
        "www.youtube-nocookie.com",
    };

    private static readonly HashSet<string> ShortHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtu.be",
        "www.youtu.be",
    };

    // Putanje oblika /{prefiks}/{VideoId}.
    private static readonly HashSet<string> VideoIdPathPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "shorts",
        "embed",
        "live",
        "v",
    };

    private YouTubeLocation(string videoId)
    {
        VideoId = videoId;
        // VideoId razlikuje velika i mala slova, pa se ne menja.
        Id = TrackId.Create(Scheme, videoId);
        WatchUrl = new Uri(WatchUrlPrefix + videoId);
    }

    public string VideoId { get; }

    /// <summary>Kanonski URL videa, za yt-dlp i M3U.</summary>
    public Uri WatchUrl { get; }

    public override TrackId Id { get; }

    public override string DisplayName => VideoId;

    public static YouTubeLocation FromVideoId(string videoId) =>
        IsValidVideoId(videoId)
            ? new YouTubeLocation(videoId)
            : throw new ArgumentException($"'{videoId}' nije ispravan YouTube VideoId.", nameof(videoId));

    /// <summary>Da li je host YouTube-ov (youtube.com i varijante, youtu.be).</summary>
    public static bool IsYouTubeHost(string host)
    {
        ArgumentNullException.ThrowIfNull(host);

        return FullHosts.Contains(host) || ShortHosts.Contains(host);
    }

    public static bool IsValidVideoId([NotNullWhen(true)] string? videoId) =>
        videoId is { Length: VideoIdLength } && videoId.All(IsVideoIdChar);

    /// <summary>
    /// Prepoznaje YouTube URL videa (watch, youtu.be, shorts, embed, live) i izvlači VideoId.
    /// Ostali parametri (list, t, si...) se ignorišu. Nevažeći ulaz vraća false.
    /// </summary>
    public static bool TryParse([NotNullWhen(true)] string? text, [NotNullWhen(true)] out YouTubeLocation? location)
    {
        location = null;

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
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        var videoId = ExtractVideoId(uri);
        if (!IsValidVideoId(videoId))
        {
            return false;
        }

        location = new YouTubeLocation(videoId);
        return true;
    }

    private static string? ExtractVideoId(Uri uri)
    {
        var segments = uri.AbsolutePath.Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        if (ShortHosts.Contains(uri.Host))
        {
            return segments.Length > 0 ? segments[0] : null;
        }

        if (!FullHosts.Contains(uri.Host) || segments.Length == 0)
        {
            return null;
        }

        if (segments.Length == 1 && string.Equals(segments[0], WatchPath, StringComparison.OrdinalIgnoreCase))
        {
            return GetQueryValue(uri.Query, VideoIdQueryKey);
        }

        return segments.Length >= 2 && VideoIdPathPrefixes.Contains(segments[0]) ? segments[1] : null;
    }

    private static string? GetQueryValue(string query, string key)
    {
        foreach (var pair in query.TrimStart(QueryStart).Split(QuerySeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var separatorIndex = pair.IndexOf(QueryKeyValueSeparator, StringComparison.Ordinal);
            if (separatorIndex > 0 && string.Equals(pair[..separatorIndex], key, StringComparison.Ordinal))
            {
                return pair[(separatorIndex + 1)..];
            }
        }

        return null;
    }

    private static bool IsVideoIdChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '-' or '_';
}
