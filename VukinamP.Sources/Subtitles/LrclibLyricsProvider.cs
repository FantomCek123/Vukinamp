using System.Globalization;
using System.Text;
using System.Text.Json;

namespace VukinamP.Sources.Subtitles;

/// <summary>
/// LRCLIB (<c>lrclib.net</c>): besplatna baza tekstova pesama sa vremenom svakog stiha (LRC), bez naloga i ključa.
/// Tekst stiže odmah uz rezultat; nude se samo tekstovi sa vremenom (obični tekst ne može da prati pesmu).
/// </summary>
public sealed class LrclibLyricsProvider : ISubtitleProvider
{
    public const string ProviderName = "lrclib.net";

    /// <summary>Tekst je za isto izdanje kad se trajanja razlikuju najviše ovoliko.</summary>
    public static readonly TimeSpan SameDurationTolerance = TimeSpan.FromSeconds(3);

    private const string LyricsLanguage = "Lyrics";
    private const string LyricsFormat = "lrc";

    private static readonly Uri SearchUri = new("https://lrclib.net/api/search");

    private readonly HttpClient _client;

    public LrclibLyricsProvider(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public string Name => ProviderName;

    public bool IsForLyrics => true;

    public async Task<IReadOnlyList<SubtitleSearchResult>> SearchAsync(SubtitleSearchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (GetSearchUri(request) is not { } uri)
        {
            return [];
        }

        var content = await SubtitleHttp.GetAsync(_client, uri, cancellationToken).ConfigureAwait(false);
        return ParseResults(Encoding.UTF8.GetString(content), request.Duration);
    }

    public Task<byte[]> DownloadAsync(SubtitleSearchResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Content is { Length: > 0 } text
            ? Task.FromResult(Encoding.UTF8.GetBytes(text))
            : throw new SubtitleServiceException("Tekst pesme je prazan.");
    }

    /// <summary>
    /// Upit: izvođač i naslov kad su poznati (tačnije), inače slobodan tekst; null kad nema šta da se traži.
    /// </summary>
    public static Uri? GetSearchUri(SubtitleSearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var artist = request.Artist.Trim();
        var title = request.Title.Trim();
        var query = request.Query.Trim();
        string parameters;
        if (artist.Length > 0 && title.Length > 0 && IsSameAsTags(query, artist, title))
        {
            parameters = "track_name=" + Uri.EscapeDataString(title) + "&artist_name=" + Uri.EscapeDataString(artist);
        }
        else if (query.Length > 0)
        {
            parameters = "q=" + Uri.EscapeDataString(query);
        }
        else
        {
            return null;
        }

        return new UriBuilder(SearchUri) { Query = parameters }.Uri;
    }

    /// <summary>Rezultati iz JSON odgovora; samo tekstovi sa vremenom, ne instrumentali.</summary>
    public IReadOnlyList<SubtitleSearchResult> ParseResults(string json, TimeSpan? duration)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var results = new List<SubtitleSearchResult>();
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || GetString(item, "syncedLyrics") is not { Length: > 0 } synced
                    || (item.TryGetProperty("instrumental", out var instrumental) && instrumental.ValueKind == JsonValueKind.True))
                {
                    continue;
                }

                var id = item.TryGetProperty("id", out var idValue) ? idValue.GetRawText() : string.Empty;
                var seconds = item.TryGetProperty("duration", out var durationValue) && durationValue.ValueKind == JsonValueKind.Number
                    ? durationValue.GetDouble()
                    : (double?)null;
                results.Add(new SubtitleSearchResult(this, id, FormatName(item, seconds), null, LyricsLanguage, LyricsFormat)
                {
                    Content = synced,
                    IsExactMatch = duration is { } wanted && seconds is { } found
                        && (TimeSpan.FromSeconds(found) - wanted).Duration() <= SameDurationTolerance,
                });
            }

            return results;
        }
        catch (JsonException exception)
        {
            throw new SubtitleServiceException("lrclib.net je vratio neispravan odgovor.", exception);
        }
    }

    // Korisnik je u prozoru promenio upit: tada važi njegov tekst, a ne tagovi pesme.
    private static bool IsSameAsTags(string query, string artist, string title) =>
        query.Length == 0 || string.Equals(query, artist + " - " + title, StringComparison.OrdinalIgnoreCase);

    private static string FormatName(JsonElement item, double? seconds)
    {
        var name = $"{GetString(item, "artistName")} - {GetString(item, "trackName")}";
        var album = GetString(item, "albumName");
        if (album.Length > 0)
        {
            name += $" ({album})";
        }

        if (seconds is { } value)
        {
            name += " " + TimeSpan.FromSeconds(Math.Round(value)).ToString(@"m\:ss", CultureInfo.InvariantCulture);
        }

        return name;
    }

    private static string GetString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
}
