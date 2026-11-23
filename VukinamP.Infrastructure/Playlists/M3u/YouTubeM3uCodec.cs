using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Media;

namespace VukinamP.Infrastructure.Playlists.M3u;

/// <summary>YouTube video u M3U: čita sve podržane oblike URL-a, upisuje kanonski watch URL.</summary>
public sealed class YouTubeM3uCodec : IM3uLocationCodec
{
    public bool TryParse(string entry, string baseDirectory, [NotNullWhen(true)] out MediaLocation? location)
    {
        if (YouTubeLocation.TryParse(entry, out var youTubeLocation))
        {
            location = youTubeLocation;
            return true;
        }

        location = null;
        return false;
    }

    public bool TryFormat(MediaLocation location, string baseDirectory, [NotNullWhen(true)] out string? entry)
    {
        if (location is YouTubeLocation youTubeLocation)
        {
            entry = youTubeLocation.WatchUrl.AbsoluteUri;
            return true;
        }

        entry = null;
        return false;
    }
}
