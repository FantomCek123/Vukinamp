using System.Globalization;
using System.Text;
using System.Text.Json;

namespace VukinamP.Sources.Subtitles;

/// <summary>
/// OpenSubtitles.org preko starog REST interfejsa (<c>rest.opensubtitles.org</c>), koji ne traži nalog ni ključ.
/// Traži po otisku fajla (tačno izdanje) i po nazivu (sa sezonom i epizodom), za svaki jezik posebno.
/// </summary>
/// <remarks>
/// Pravila servisa: jedan jezik po upitu (lista jezika daje 400), parametri u putanji po abecedi, naziv malim slovima,
/// zaglavlje <c>X-User-Agent</c> sa imenom klijenta (javno ime za programe bez sopstvenog: <c>TemporaryUserAgent</c>).
/// Titlovi stižu kao <c>.gz</c>.
/// </remarks>
public sealed class OpenSubtitlesProvider : ISubtitleProvider
{
    public const string ProviderName = "OpenSubtitles.org";

    private const string ClientHeader = "X-User-Agent";
    private const string ClientName = "TemporaryUserAgent";
    private const string HashMatch = "moviehash";

    private static readonly Uri SearchBase = new("https://rest.opensubtitles.org/search/");

    private readonly HttpClient _client;

    public OpenSubtitlesProvider(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public string Name => ProviderName;

    public bool IsForLyrics => false;

    public async Task<IReadOnlyList<SubtitleSearchResult>> SearchAsync(SubtitleSearchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var results = new List<SubtitleSearchResult>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var language in request.Languages)
        {
            if (SubtitleLanguages.Get(language) is not { } info)
            {
                continue;
            }

            foreach (var path in GetSearchPaths(request, info.ServiceCode))
            {
                var found = await SearchPathAsync(path, cancellationToken).ConfigureAwait(false);
                results.AddRange(found.Where(result => seen.Add(result.Id)));
            }
        }

        return results;
    }

    public async Task<byte[]> DownloadAsync(SubtitleSearchResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.DownloadUri is not { } uri)
        {
            throw new SubtitleServiceException("Titl nema adresu za skidanje.");
        }

        var content = await SubtitleHttp.GetAsync(_client, uri, cancellationToken).ConfigureAwait(false);
        return SubtitleHttp.Unpack(content);
    }

    /// <summary>Putanje upita za jedan jezik: po otisku fajla (ako ga ima), pa po nazivu (ako ga ima).</summary>
    public static IReadOnlyList<string> GetSearchPaths(SubtitleSearchRequest request, string languageCode)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(languageCode);

        var paths = new List<string>();
        var language = "sublanguageid-" + languageCode;
        if (request.MovieHash is { Length: > 0 } hash && request.FileSize is > 0 and var size)
        {
            paths.Add(string.Create(CultureInfo.InvariantCulture, $"moviebytesize-{size}/moviehash-{hash.ToLowerInvariant()}/{language}"));
        }

        var query = request.Query.Trim();
        if (query.Length > 0)
        {
            // Po abecedi: episode, query, season, sublanguageid.
            var builder = new StringBuilder();
            if (request.Episode is > 0 and var episode)
            {
                builder.Append(CultureInfo.InvariantCulture, $"episode-{episode}/");
            }

            builder.Append("query-").Append(Uri.EscapeDataString(query.ToLowerInvariant())).Append('/');
            if (request.Season is > 0 and var season)
            {
                builder.Append(CultureInfo.InvariantCulture, $"season-{season}/");
            }

            builder.Append(language);
            paths.Add(builder.ToString());
        }

        return paths;
    }

    /// <summary>Rezultati iz JSON odgovora (titlovi u više delova i formati koje program ne čita se preskaču).</summary>
    public IReadOnlyList<SubtitleSearchResult> ParseResults(string json)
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
                if (ParseResult(item) is { } result)
                {
                    results.Add(result);
                }
            }

            return results;
        }
        catch (JsonException exception)
        {
            throw new SubtitleServiceException("OpenSubtitles.org je vratio neispravan odgovor.", exception);
        }
    }

    private async Task<IReadOnlyList<SubtitleSearchResult>> SearchPathAsync(string path, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, new Uri(SearchBase, path));
        message.Headers.TryAddWithoutValidation(ClientHeader, ClientName);
        var content = await SubtitleHttp.SendAsync(_client, message, cancellationToken).ConfigureAwait(false);
        return ParseResults(Encoding.UTF8.GetString(content));
    }

    private SubtitleSearchResult? ParseResult(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var format = GetString(item, "SubFormat").ToLowerInvariant();
        var link = GetString(item, "SubDownloadLink");
        var id = GetString(item, "IDSubtitleFile");
        var parts = GetString(item, "SubSumCD");
        if (format is not ("srt" or "vtt") || id.Length == 0 || parts is not ("" or "1")
            || !Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        var code = GetString(item, "SubLanguageID");
        var language = SubtitleLanguages.FromServiceCode(code);
        var languageName = GetString(item, "LanguageName");
        var fileName = GetString(item, "SubFileName");
        return new SubtitleSearchResult(
            this,
            id,
            fileName.Length > 0 ? fileName : GetString(item, "MovieName"),
            language?.Language,
            languageName.Length > 0 ? languageName : language?.Name ?? code,
            format)
        {
            Downloads = int.TryParse(GetString(item, "SubDownloadsCnt"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var downloads) ? downloads : 0,
            IsExactMatch = string.Equals(GetString(item, "MatchedBy"), HashMatch, StringComparison.OrdinalIgnoreCase),
            DownloadUri = uri,
        };
    }

    private static string GetString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String ? value.GetString() ?? string.Empty
            : item.TryGetProperty(name, out value) && value.ValueKind is JsonValueKind.Number ? value.GetRawText()
            : string.Empty;
}
