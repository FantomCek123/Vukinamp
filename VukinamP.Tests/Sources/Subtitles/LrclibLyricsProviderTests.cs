using System.Text;
using VukinamP.Sources.Subtitles;

namespace VukinamP.Tests.Sources.Subtitles;

public sealed class LrclibLyricsProviderTests
{
    private const string SearchJson = """
        [
          {"id":1,"trackName":"Pesma","artistName":"Izvođač","albumName":"Album","duration":200.0,"instrumental":false,"plainLyrics":"Prvi stih","syncedLyrics":"[00:01.00] Prvi stih\n[00:05.00] Drugi stih"},
          {"id":2,"trackName":"Pesma","artistName":"Izvođač","albumName":"Uživo","duration":260.0,"instrumental":false,"plainLyrics":"Prvi stih","syncedLyrics":"[00:02.00] Prvi stih"},
          {"id":3,"trackName":"Pesma","artistName":"Izvođač","albumName":"","duration":200.0,"instrumental":false,"plainLyrics":"Samo tekst","syncedLyrics":null},
          {"id":4,"trackName":"Pesma","artistName":"Izvođač","albumName":"","duration":200.0,"instrumental":true,"plainLyrics":null,"syncedLyrics":"[00:00.00] "}
        ]
        """;

    [Fact]
    public void SearchUri_UsesArtistAndTitle_UnlessTheUserTypedSomethingElse()
    {
        var request = new SubtitleSearchRequest { Artist = "Riblja Čorba", Title = "Lutka", Query = "Riblja Čorba - Lutka" };

        Assert.Equal(
            "https://lrclib.net/api/search?track_name=Lutka&artist_name=Riblja%20%C4%8Corba",
            LrclibLyricsProvider.GetSearchUri(request)!.AbsoluteUri);
        Assert.Equal(
            "https://lrclib.net/api/search?q=neki%20drugi%20tekst",
            LrclibLyricsProvider.GetSearchUri(request with { Query = "neki drugi tekst" })!.AbsoluteUri);
        Assert.Null(LrclibLyricsProvider.GetSearchUri(new SubtitleSearchRequest()));
    }

    [Fact]
    public void ParseResults_OnlySyncedLyrics_SameLengthIsExact()
    {
        using var client = new HttpClient();
        var provider = new LrclibLyricsProvider(client);

        var results = provider.ParseResults(SearchJson, TimeSpan.FromSeconds(201));

        Assert.Equal(["1", "2"], results.Select(result => result.Id));
        Assert.True(results[0].IsExactMatch);
        Assert.False(results[1].IsExactMatch);
        Assert.Equal("Izvođač - Pesma (Album) 3:20", results[0].FileName);
        Assert.Equal("lrc", results[0].Format);
        Assert.Null(results[0].Language);
    }

    [Fact]
    public async Task Search_AndDownload_GiveTheSyncedText()
    {
        using var handler = new FakeHttpHandler((_, _) => FakeHttpHandler.Text(SearchJson));
        using var client = handler.CreateClient();
        var provider = new LrclibLyricsProvider(client);

        var results = await provider.SearchAsync(new SubtitleSearchRequest { Artist = "Izvođač", Title = "Pesma", Duration = TimeSpan.FromSeconds(200) });
        var content = await provider.DownloadAsync(results[0]);

        Assert.Equal("[00:01.00] Prvi stih\n[00:05.00] Drugi stih", Encoding.UTF8.GetString(content));
        Assert.Single(handler.Requests);
    }
}
