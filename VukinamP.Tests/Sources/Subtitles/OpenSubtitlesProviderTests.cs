using System.IO.Compression;
using System.Net;
using System.Text;
using VukinamP.Sources.Subtitles;

namespace VukinamP.Tests.Sources.Subtitles;

public sealed class OpenSubtitlesProviderTests
{
    // Skraćen pravi odgovor rest.opensubtitles.org: srt po otisku, srt po nazivu, titl u dva dela i .sub (preskaču se).
    private const string SearchJson = """
        [
          {"MatchedBy":"moviehash","IDSubtitleFile":"101","SubFileName":"Film.2010.1080p.srt","SubLanguageID":"scc","LanguageName":"Serbian","SubFormat":"srt","SubSumCD":"1","SubDownloadsCnt":"120","SubDownloadLink":"https://dl.opensubtitles.org/en/download/src-api/vrf-1/filead/101.gz"},
          {"MatchedBy":"fulltext","IDSubtitleFile":"102","SubFileName":"Film DVD.srt","SubLanguageID":"scc","LanguageName":"Serbian","SubFormat":"srt","SubSumCD":"1","SubDownloadsCnt":"20771","SubDownloadLink":"https://dl.opensubtitles.org/en/download/src-api/vrf-2/filead/102.gz"},
          {"MatchedBy":"fulltext","IDSubtitleFile":"103","SubFileName":"Film CD1.srt","SubLanguageID":"scc","LanguageName":"Serbian","SubFormat":"srt","SubSumCD":"2","SubDownloadsCnt":"5","SubDownloadLink":"https://dl.opensubtitles.org/en/download/src-api/vrf-3/filead/103.gz"},
          {"MatchedBy":"fulltext","IDSubtitleFile":"104","SubFileName":"Film.sub","SubLanguageID":"scc","LanguageName":"Serbian","SubFormat":"sub","SubSumCD":"1","SubDownloadsCnt":"5","SubDownloadLink":"https://dl.opensubtitles.org/en/download/src-api/vrf-4/filead/104.gz"}
        ]
        """;

    [Fact]
    public void SearchPaths_HashThenTitle_ParametersInAlphabeticalOrder_TitleInLowercase()
    {
        var request = new SubtitleSearchRequest
        {
            Query = "Breaking Bad",
            Season = 2,
            Episode = 3,
            MovieHash = "8E245D9679D31E12",
            FileSize = 12909756,
        };

        Assert.Equal(
            [
                "moviebytesize-12909756/moviehash-8e245d9679d31e12/sublanguageid-scc",
                "episode-3/query-breaking%20bad/season-2/sublanguageid-scc",
            ],
            OpenSubtitlesProvider.GetSearchPaths(request, "scc"));

        // Bez otiska i bez sezone: samo naziv.
        Assert.Equal(["query-inception/sublanguageid-eng"], OpenSubtitlesProvider.GetSearchPaths(new SubtitleSearchRequest { Query = "Inception" }, "eng"));
    }

    [Fact]
    public void ParseResults_KeepsSrt_SkipsMultiPartAndOtherFormats()
    {
        using var client = new HttpClient();
        var provider = new OpenSubtitlesProvider(client);

        var results = provider.ParseResults(SearchJson);

        Assert.Equal(["101", "102"], results.Select(result => result.Id));
        var first = results[0];
        Assert.True(first.IsExactMatch);
        Assert.Equal(SubtitleLanguage.Serbian, first.Language);
        Assert.Equal("Serbian", first.LanguageName);
        Assert.Equal("srt", first.Format);
        Assert.Equal(120, first.Downloads);
        Assert.False(results[1].IsExactMatch);
        Assert.Equal(20771, results[1].Downloads);
    }

    [Fact]
    public async Task Search_AsksEachLanguageSeparately_WithClientHeader_AndDropsDuplicates()
    {
        using var handler = new FakeHttpHandler((request, _) => FakeHttpHandler.Text(
            request.RequestUri!.AbsolutePath.EndsWith("-scc", StringComparison.Ordinal) ? SearchJson : "[]"));
        using var client = handler.CreateClient();
        var provider = new OpenSubtitlesProvider(client);

        var results = await provider.SearchAsync(new SubtitleSearchRequest
        {
            Query = "Film",
            MovieHash = "0123456789abcdef",
            FileSize = 1000,
            Languages = [SubtitleLanguage.Serbian, SubtitleLanguage.English],
        });

        // Dva upita po jeziku (otisak, naziv); isti titlovi iz oba srpska upita se vide jednom.
        Assert.Equal(4, handler.Requests.Count);
        Assert.All(handler.Requests, request => Assert.Equal("TemporaryUserAgent", Assert.Single(request.Request.Headers.GetValues("X-User-Agent"))));
        Assert.Equal(["101", "102"], results.Select(result => result.Id));
    }

    [Fact]
    public async Task Download_UnpacksGzip()
    {
        var subtitle = "1\r\n00:00:01,000 --> 00:00:02,000\r\nZdravo\r\n"u8.ToArray();
        using var handler = new FakeHttpHandler((_, _) => FakeHttpHandler.Bytes(Gzip(subtitle)));
        using var client = handler.CreateClient();
        var provider = new OpenSubtitlesProvider(client);
        var result = provider.ParseResults(SearchJson)[0];

        var content = await provider.DownloadAsync(result);

        Assert.Equal(subtitle, content);
        Assert.Equal(result.DownloadUri, handler.Requests[0].Request.RequestUri);
    }

    [Fact]
    public async Task ServerError_IsServiceException()
    {
        using var handler = new FakeHttpHandler((_, _) => FakeHttpHandler.Text("down", HttpStatusCode.ServiceUnavailable));
        using var client = handler.CreateClient();
        var provider = new OpenSubtitlesProvider(client);

        await Assert.ThrowsAsync<SubtitleServiceException>(() => provider.SearchAsync(new SubtitleSearchRequest
        {
            Query = "Film",
            Languages = [SubtitleLanguage.English],
        }));
    }

    internal static byte[] Gzip(byte[] content)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            gzip.Write(content);
        }

        return output.ToArray();
    }

    internal static string Utf8(byte[] bytes) => Encoding.UTF8.GetString(bytes);
}
