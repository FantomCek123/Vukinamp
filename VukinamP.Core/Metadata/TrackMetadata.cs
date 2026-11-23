using VukinamP.Core.Tracks;

namespace VukinamP.Core.Metadata;

/// <summary>Podaci o pesmi pročitani iz fajla (tagovi i trajanje). Prazan tekst i null znače "nije poznato".</summary>
public sealed record TrackMetadata
{
    public string Title
    {
        get;
        init => field = value?.Trim() ?? string.Empty;
    } = string.Empty;

    public string Artist
    {
        get;
        init => field = value?.Trim() ?? string.Empty;
    } = string.Empty;

    public TimeSpan? Duration
    {
        get;
        init => field = value > TimeSpan.Zero ? value : null;
    }

    /// <summary>Pesma sa ovim podacima; ono što fajl ne zna ostaje kakvo je bilo (npr. naslov iz #EXTINF).</summary>
    public Track ApplyTo(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);

        return track with
        {
            Title = Title.Length > 0 ? Title : track.Title,
            Artist = Artist.Length > 0 ? Artist : track.Artist,
            Duration = Duration ?? track.Duration,
        };
    }
}
