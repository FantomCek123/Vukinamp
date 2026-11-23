using VukinamP.Sources.Subtitles;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources.Subtitles;

public sealed class SubtitleSearchServiceTests
{
    [Fact]
    public void Rank_ExactMatchFirst_ThenLanguageOrder_ThenDownloads()
    {
        var provider = new FakeProvider("A", []);
        SubtitleSearchResult Result(string id, SubtitleLanguage? language, int downloads, bool exact = false) =>
            new(provider, id, id, language, language?.ToString() ?? "?", "srt") { Downloads = downloads, IsExactMatch = exact };

        var ranked = SubtitleSearchService.Rank(
            [
                Result("en-popular", SubtitleLanguage.English, 900),
                Result("sr-few", SubtitleLanguage.Serbian, 10),
                Result("unknown", null, 5000),
                Result("en-exact", SubtitleLanguage.English, 1, exact: true),
                Result("sr-popular", SubtitleLanguage.Serbian, 500),
            ],
            [SubtitleLanguage.Serbian, SubtitleLanguage.English]);

        Assert.Equal(["en-exact", "sr-popular", "sr-few", "en-popular", "unknown"], ranked.Select(result => result.Id));
    }

    [Fact]
    public async Task ProviderThatFails_DoesNotHideTheOthers()
    {
        var working = new FakeProvider("Radi", [("1", SubtitleLanguage.English)]);
        var broken = new FakeProvider("Ne radi", [], fail: true);
        using var service = new SubtitleSearchService([working, broken]);

        var outcome = await service.SearchAsync(new SubtitleSearchRequest { Query = "Film", Languages = [SubtitleLanguage.English] }, service.Providers);

        Assert.Equal("1", Assert.Single(outcome.Results).Id);
        var failure = Assert.Single(outcome.Failures);
        Assert.Equal("Ne radi", failure.Provider);
    }

    [Fact]
    public async Task VideoFile_GetsItsHash_BeforeAskingMovieServices()
    {
        using var folder = new TempDirectory();
        var video = folder.Combine("Film.mp4");
        File.WriteAllBytes(video, new byte[MovieHash.ChunkSize * 2]);
        var provider = new FakeProvider("Filmovi", []);
        using var service = new SubtitleSearchService([provider]);

        await service.SearchAsync(new SubtitleSearchRequest { Query = "Film", FilePath = video }, service.Providers);

        var request = Assert.Single(provider.Requests);
        Assert.Equal("0000000000020000", request.MovieHash);
        Assert.Equal(MovieHash.ChunkSize * 2, request.FileSize);
    }

    [Fact]
    public void ProvidersForAll_SongGetsLyrics_VideoGetsSubtitles()
    {
        var movies = new FakeProvider("Filmovi", []);
        var lyrics = new FakeProvider("Tekstovi", [], isForLyrics: true);
        using var service = new SubtitleSearchService([movies, lyrics]);

        Assert.Equal([movies], service.GetProvidersFor(isSong: false));
        Assert.Equal([lyrics], service.GetProvidersFor(isSong: true));
    }

    [Fact]
    public async Task EmptyDownload_IsAnError()
    {
        var provider = new FakeProvider("A", [("1", SubtitleLanguage.English)]) { Content = [] };
        using var service = new SubtitleSearchService([provider]);
        var result = (await provider.SearchAsync(new SubtitleSearchRequest())).Single();

        await Assert.ThrowsAsync<SubtitleServiceException>(() => service.DownloadAsync(result));
    }

    internal sealed class FakeProvider(string name, IReadOnlyList<(string Id, SubtitleLanguage Language)> results, bool fail = false, bool isForLyrics = false)
        : ISubtitleProvider
    {
        private readonly List<SubtitleSearchRequest> _requests = [];

        public string Name => name;

        public bool IsForLyrics => isForLyrics;

        public byte[] Content { get; init; } = "1\n00:00:01,000 --> 00:00:02,000\nTitl\n"u8.ToArray();

        public IReadOnlyList<SubtitleSearchRequest> Requests => _requests;

        public Task<IReadOnlyList<SubtitleSearchResult>> SearchAsync(SubtitleSearchRequest request, CancellationToken cancellationToken = default)
        {
            _requests.Add(request);
            if (fail)
            {
                throw new SubtitleServiceException(name + " nije dostupan.");
            }

            IReadOnlyList<SubtitleSearchResult> found =
            [
                .. results.Select(result => new SubtitleSearchResult(this, result.Id, $"Film.{result.Id}.srt", result.Language, result.Language.ToString(), "srt")),
            ];
            return Task.FromResult(found);
        }

        public Task<byte[]> DownloadAsync(SubtitleSearchResult result, CancellationToken cancellationToken = default) => Task.FromResult(Content);
    }
}
