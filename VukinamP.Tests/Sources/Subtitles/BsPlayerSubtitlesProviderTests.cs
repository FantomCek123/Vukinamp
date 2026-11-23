using VukinamP.Sources.Subtitles;

namespace VukinamP.Tests.Sources.Subtitles;

public sealed class BsPlayerSubtitlesProviderTests
{
    private const string LogInResponse = """
        <?xml version="1.0" encoding="UTF-8"?>
        <SOAP-ENV:Envelope xmlns:SOAP-ENV="http://schemas.xmlsoap.org/soap/envelope/" xmlns:ns1="http://api.bsplayer-subtitles.com/v1.php" xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><SOAP-ENV:Body><ns1:logInResponse><return xsi:type="ns1:SubtitlesResult"><result xsi:type="xsd:string">200</result><status xsi:type="xsd:string">OK</status><data xsi:type="xsd:string">ae93674bff43e178826689cd20d7967a</data></return></ns1:logInResponse></SOAP-ENV:Body></SOAP-ENV:Envelope>
        """;

    private const string SearchResponse = """
        <?xml version="1.0" encoding="UTF-8"?>
        <SOAP-ENV:Envelope xmlns:SOAP-ENV="http://schemas.xmlsoap.org/soap/envelope/" xmlns:ns1="http://api.bsplayer-subtitles.com/v1.php" xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><SOAP-ENV:Body><ns1:searchSubtitlesResponse><return xsi:type="ns1:SearchResult"><result xsi:type="ns1:SubtitlesResult"><result xsi:type="xsd:string">200</result><status xsi:type="xsd:string">OK</status><data xsi:type="xsd:string">2</data></result><data><item><subID xsi:type="xsd:int">555</subID><subSize xsi:type="xsd:int">40000</subSize><subDownloadLink xsi:type="xsd:string">http://s1.api.bsplayer-subtitles.com/download.php?id=555</subDownloadLink><subLang xsi:type="xsd:string">eng</subLang><subName xsi:type="xsd:string">Film.2010.720p.srt</subName><subFormat xsi:type="xsd:string">srt</subFormat></item><item><subID xsi:type="xsd:int">556</subID><subDownloadLink xsi:type="xsd:string">http://s1.api.bsplayer-subtitles.com/download.php?id=556</subDownloadLink><subLang xsi:type="xsd:string">eng</subLang><subName xsi:type="xsd:string">Film.sub</subName><subFormat xsi:type="xsd:string">sub</subFormat></item></data></return></ns1:searchSubtitlesResponse></SOAP-ENV:Body></SOAP-ENV:Envelope>
        """;

    private const string NotFoundResponse = """
        <?xml version="1.0" encoding="UTF-8"?>
        <SOAP-ENV:Envelope xmlns:SOAP-ENV="http://schemas.xmlsoap.org/soap/envelope/" xmlns:ns1="http://api.bsplayer-subtitles.com/v1.php"><SOAP-ENV:Body><ns1:searchSubtitlesResponse><return><result><result>402</result><status>Not found</status><data>0</data></result><data><item><subID>0</subID><subDownloadLink/></item></data></return></ns1:searchSubtitlesResponse></SOAP-ENV:Body></SOAP-ENV:Envelope>
        """;

    [Fact]
    public async Task Search_LogsIn_SearchesByHash_AndLogsOut()
    {
        using var handler = new FakeHttpHandler((request, body) =>
        {
            var action = Assert.Single(request.Headers.GetValues("SOAPAction"));
            return FakeHttpHandler.Text(action.Contains("#logIn", StringComparison.Ordinal) ? LogInResponse
                : action.Contains("#searchSubtitles", StringComparison.Ordinal) ? SearchResponse
                : LogInResponse);
        });
        using var client = handler.CreateClient();
        var provider = new BsPlayerSubtitlesProvider(client);

        var results = await provider.SearchAsync(new SubtitleSearchRequest
        {
            MovieHash = "8E245D9679D31E12",
            FileSize = 12909756,
            Languages = [SubtitleLanguage.English, SubtitleLanguage.Serbian],
        });

        var requests = handler.Requests;
        Assert.Equal(3, requests.Count);
        Assert.Contains("#logIn", Assert.Single(requests[0].Request.Headers.GetValues("SOAPAction")), StringComparison.Ordinal);
        var search = requests[1].Body!;
        Assert.Contains("<handle>ae93674bff43e178826689cd20d7967a</handle>", search, StringComparison.Ordinal);
        Assert.Contains("<movieHash>8e245d9679d31e12</movieHash>", search, StringComparison.Ordinal);
        Assert.Contains("<movieSize>12909756</movieSize>", search, StringComparison.Ordinal);
        Assert.Contains("<languageId>eng,scc,srp</languageId>", search, StringComparison.Ordinal);
        Assert.Contains("#logOut", Assert.Single(requests[2].Request.Headers.GetValues("SOAPAction")), StringComparison.Ordinal);

        // .sub se preskače; rezultat je uvek za baš ovaj fajl.
        var result = Assert.Single(results);
        Assert.Equal("Film.2010.720p.srt", result.FileName);
        Assert.Equal(SubtitleLanguage.English, result.Language);
        Assert.True(result.IsExactMatch);
        Assert.Equal(new Uri("http://s1.api.bsplayer-subtitles.com/download.php?id=555"), result.DownloadUri);
    }

    [Fact]
    public async Task WithoutFileHash_AsksNothing()
    {
        using var handler = new FakeHttpHandler((_, _) => throw new InvalidOperationException("Ne sme da pita servis."));
        using var client = handler.CreateClient();
        var provider = new BsPlayerSubtitlesProvider(client);

        var results = await provider.SearchAsync(new SubtitleSearchRequest { Query = "Film", Languages = [SubtitleLanguage.English] });

        Assert.Empty(results);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void NotFound_IsEmpty_OtherCodesAreErrors()
    {
        using var client = new HttpClient();
        var provider = new BsPlayerSubtitlesProvider(client);

        Assert.Empty(provider.ParseResults(NotFoundResponse));
        Assert.Throws<SubtitleServiceException>(() => provider.ParseResults(NotFoundResponse.Replace(">402<", ">505<", StringComparison.Ordinal)));
        Assert.Throws<SubtitleServiceException>(() => provider.ParseResults("ovo nije xml"));
    }
}
