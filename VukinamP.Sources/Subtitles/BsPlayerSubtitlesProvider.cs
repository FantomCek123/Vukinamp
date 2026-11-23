using System.Globalization;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace VukinamP.Sources.Subtitles;

/// <summary>
/// bsplayer-subtitles.com, baza titlova BS.Playera (SOAP; prijava bez naloga). Traži samo po otisku fajla, pa nalazi
/// titlove za baš to izdanje filma ili epizode.
/// </summary>
/// <remarks>
/// Postupak kao kod BS.Playera: <c>logIn</c> (prazno ime i lozinka) daje ručku, <c>searchSubtitles</c> sa otiskom,
/// veličinom i jezicima, pa <c>logOut</c>. Kod rezultata 200 je uspeh, 402 "nije pronađeno". Titlovi stižu kao
/// <c>.gz</c>. Servis radi samo preko HTTP-a.
/// </remarks>
public sealed class BsPlayerSubtitlesProvider : ISubtitleProvider
{
    public const string ProviderName = "bsplayer-subtitles.com";

    private const string AppId = "BSPlayer v2.67";
    private const string ClientName = "BSPlayer/2.x (1022.12362)";
    private const string Success = "200";
    private const string NotFound = "402";

    private static readonly Uri Endpoint = new("http://s1.api.bsplayer-subtitles.com/v1.php");

    private readonly HttpClient _client;

    public BsPlayerSubtitlesProvider(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public string Name => ProviderName;

    public bool IsForLyrics => false;

    public async Task<IReadOnlyList<SubtitleSearchResult>> SearchAsync(SubtitleSearchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var codes = request.Languages
            .Select(SubtitleLanguages.Get)
            .OfType<SubtitleLanguageInfo>()
            .SelectMany(info => info.ServiceCodes)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (request.MovieHash is not { Length: > 0 } hash || request.FileSize is not > 0 || codes.Count == 0)
        {
            return [];
        }

        var handle = await LogInAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var body = string.Create(
                CultureInfo.InvariantCulture,
                $"<handle>{Escape(handle)}</handle><movieHash>{Escape(hash.ToLowerInvariant())}</movieHash><movieSize>{request.FileSize}</movieSize><languageId>{Escape(string.Join(',', codes))}</languageId><imdbId>*</imdbId>");
            var response = await CallAsync("searchSubtitles", body, cancellationToken).ConfigureAwait(false);
            return ParseResults(response);
        }
        finally
        {
            await LogOutQuietlyAsync(handle).ConfigureAwait(false);
        }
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

    /// <summary>Rezultati iz SOAP odgovora na <c>searchSubtitles</c>; prazno kad ništa nije pronađeno.</summary>
    public IReadOnlyList<SubtitleSearchResult> ParseResults(string xml)
    {
        var document = ParseXml(xml);
        var status = GetStatus(document);
        if (status == NotFound)
        {
            return [];
        }

        if (status != Success)
        {
            throw new SubtitleServiceException($"bsplayer-subtitles.com je odbio pretragu (kod {status}).");
        }

        var results = new List<SubtitleSearchResult>();
        foreach (var item in document.Descendants().Where(element => element.Name.LocalName == "item"))
        {
            var id = Child(item, "subID");
            var format = Child(item, "subFormat").ToLowerInvariant();
            var link = Child(item, "subDownloadLink");
            if (id is "" or "0" || format is not ("srt" or "vtt") || !Uri.TryCreate(link, UriKind.Absolute, out var uri))
            {
                continue;
            }

            var code = Child(item, "subLang");
            var language = SubtitleLanguages.FromServiceCode(code);
            results.Add(new SubtitleSearchResult(this, id, Child(item, "subName"), language?.Language, language?.Name ?? code, format)
            {
                IsExactMatch = true,
                DownloadUri = uri,
            });
        }

        return results;
    }

    private async Task<string> LogInAsync(CancellationToken cancellationToken)
    {
        var response = await CallAsync("logIn", $"<username></username><password></password><AppID>{AppId}</AppID>", cancellationToken).ConfigureAwait(false);
        var document = ParseXml(response);
        var handle = document.Descendants().FirstOrDefault(element => element.Name.LocalName == "return")?
            .Elements().FirstOrDefault(element => element.Name.LocalName == "data")?.Value;
        if (GetStatus(document) != Success || string.IsNullOrWhiteSpace(handle))
        {
            throw new SubtitleServiceException("Prijava na bsplayer-subtitles.com nije uspela.");
        }

        return handle;
    }

    private async Task LogOutQuietlyAsync(string handle)
    {
        try
        {
            await CallAsync("logOut", $"<handle>{Escape(handle)}</handle>", CancellationToken.None).ConfigureAwait(false);
        }
        catch (SubtitleServiceException)
        {
            // Ručka ionako ističe sama; rezultat pretrage je već tu.
        }
    }

    private async Task<string> CallAsync(string action, string arguments, CancellationToken cancellationToken)
    {
        var envelope =
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
            + "<SOAP-ENV:Envelope xmlns:SOAP-ENV=\"http://schemas.xmlsoap.org/soap/envelope/\" "
            + "xmlns:SOAP-ENC=\"http://schemas.xmlsoap.org/soap/encoding/\" "
            + "xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" "
            + $"xmlns:ns1=\"{Endpoint}\">"
            + "<SOAP-ENV:Body SOAP-ENV:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">"
            + $"<ns1:{action}>{arguments}</ns1:{action}>"
            + "</SOAP-ENV:Body></SOAP-ENV:Envelope>";

        using var message = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(envelope, Encoding.UTF8, "text/xml"),
        };
        message.Headers.TryAddWithoutValidation("SOAPAction", $"\"{Endpoint}#{action}\"");
        message.Headers.TryAddWithoutValidation("User-Agent", ClientName);
        var content = await SubtitleHttp.SendAsync(_client, message, cancellationToken).ConfigureAwait(false);
        return Encoding.UTF8.GetString(content);
    }

    private static XDocument ParseXml(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        try
        {
            return XDocument.Parse(xml);
        }
        catch (XmlException exception)
        {
            throw new SubtitleServiceException("bsplayer-subtitles.com je vratio neispravan odgovor.", exception);
        }
    }

    // Kod rezultata: return > result > result (unutrašnji element nosi broj).
    private static string GetStatus(XDocument document)
    {
        var outer = document.Descendants().FirstOrDefault(element => element.Name.LocalName == "return");
        var result = outer?.Elements().FirstOrDefault(element => element.Name.LocalName == "result");
        var inner = result?.Elements().FirstOrDefault(element => element.Name.LocalName == "result");
        return (inner ?? result)?.Value.Trim() ?? string.Empty;
    }

    private static string Child(XElement item, string name) =>
        item.Elements().FirstOrDefault(element => element.Name.LocalName == name)?.Value.Trim() ?? string.Empty;

    private static string Escape(string value) => SecurityElement.Escape(value) ?? string.Empty;
}
