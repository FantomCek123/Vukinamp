using System.Text.Json;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;

namespace VukinamP.Sources.YouTube;

/// <summary>
/// Pesme iz JSON izlaza yt-dlp-a (<c>-J</c>): jedan video, ili plejlista (<c>_type: playlist</c>) sa stavkama
/// (uz <c>--flat-playlist</c> samo id, naslov, trajanje i kanal). Preskaču se stavke koje ne mogu da se puste:
/// privatni i obrisani videi (yt-dlp ih navodi sa naslovom "[Private video]" i "[Deleted video]"), prenosi uživo i
/// najavljeni prenosi, i stavke bez ispravnog VideoId-a.
/// </summary>
public static class YtDlpTrackReader
{
    private const string TypeProperty = "_type";
    private const string PlaylistType = "playlist";
    private const string EntriesProperty = "entries";
    private const string IdProperty = "id";
    private const string TitleProperty = "title";
    private const string DurationProperty = "duration";
    private const string ArtistProperty = "artist";
    private const string CreatorProperty = "creator";
    private const string TrackProperty = "track";
    private const string LiveStatusProperty = "live_status";

    private static readonly HashSet<string> UnplayableTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "[Private video]",
        "[Deleted video]",
        "[Unavailable video]",
    };

    private static readonly HashSet<string> UnplayableLiveStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "is_live",
        "is_upcoming",
    };

    /// <summary>Pesme po redosledu; neispravan JSON baca <see cref="JsonException"/>.</summary>
    public static IReadOnlyList<Track> Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Izlaz yt-dlp-a nije JSON objekat.");
        }

        var tracks = new List<Track>();
        if (GetString(root, TypeProperty) == PlaylistType)
        {
            if (root.TryGetProperty(EntriesProperty, out var entries) && entries.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in entries.EnumerateArray())
                {
                    if (ToTrack(entry) is { } track)
                    {
                        tracks.Add(track);
                    }
                }
            }
        }
        else if (ToTrack(root) is { } track)
        {
            tracks.Add(track);
        }

        return tracks;
    }

    private static Track? ToTrack(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || GetString(element, IdProperty) is not { } id
            || !YouTubeLocation.IsValidVideoId(id))
        {
            return null;
        }

        var title = GetString(element, TitleProperty) ?? string.Empty;
        if (UnplayableTitles.Contains(title)
            || (GetString(element, LiveStatusProperty) is { } liveStatus && UnplayableLiveStatuses.Contains(liveStatus)))
        {
            return null;
        }

        // YouTube Music zna izvođača i ime pesme; za običan video naslov ostaje ceo (često već "Izvođač - Pesma").
        var artist = GetString(element, ArtistProperty) ?? GetString(element, CreatorProperty);
        var song = GetString(element, TrackProperty);
        var hasMusicData = !string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(song);

        return new Track(YouTubeLocation.FromVideoId(id))
        {
            Title = hasMusicData ? song!.Trim() : title.Trim(),
            Artist = hasMusicData ? artist!.Trim() : string.Empty,
            Duration = GetDuration(element),
        };
    }

    private static TimeSpan? GetDuration(JsonElement element) =>
        element.TryGetProperty(DurationProperty, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetDouble(out var seconds)
        && seconds >= 0
        && seconds < TimeSpan.MaxValue.TotalSeconds
            ? TimeSpan.FromSeconds(Math.Round(seconds))
            : null;

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
