using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Media;

namespace VukinamP.Infrastructure.Session;

/// <summary>YouTube video: vrednost je VideoId (nikad privremeni link za stream).</summary>
public sealed class YouTubeSessionCodec : ISessionLocationCodec
{
    public string Kind => YouTubeLocation.Scheme;

    public bool TryFormat(MediaLocation location, [NotNullWhen(true)] out string? value)
    {
        value = (location as YouTubeLocation)?.VideoId;
        return value is not null;
    }

    public bool TryParse(string value, [NotNullWhen(true)] out MediaLocation? location)
    {
        location = YouTubeLocation.IsValidVideoId(value) ? YouTubeLocation.FromVideoId(value) : null;
        return location is not null;
    }
}
