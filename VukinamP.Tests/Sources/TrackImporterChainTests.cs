using VukinamP.Core.Importing;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.Sources.Importing;

namespace VukinamP.Tests.Sources;

public sealed class TrackImporterChainTests
{
    [Fact]
    public async Task ImportAsync_GoesToFirstImporterThatKnowsSource()
    {
        var urls = new FakeImporter("url", source => source.StartsWith("https://", StringComparison.Ordinal));
        var all = new FakeImporter("all", _ => true);
        var chain = new TrackImporterChain([urls, all]);

        var fromUrl = await chain.ImportAsync("https://x");
        var fromPath = await chain.ImportAsync(@"C:\a.mp3");

        Assert.Equal("url", Assert.Single(fromUrl.Tracks).Title);
        Assert.Equal("all", Assert.Single(fromPath.Tracks).Title);
        Assert.Equal(["https://x"], urls.Imported);
        Assert.Equal([@"C:\a.mp3"], all.Imported);
    }

    [Fact]
    public async Task ImportAsync_UnknownSource_IsUnsupported()
    {
        var chain = new TrackImporterChain([new FakeImporter("none", _ => false)]);

        var result = await chain.ImportAsync("ftp://x");

        Assert.False(chain.CanImport("ftp://x"));
        Assert.Empty(result.Tracks);
        Assert.Equal(new TrackImportIssue("ftp://x", TrackImportProblem.Unsupported), Assert.Single(result.Issues));
    }

    [Fact]
    public void Constructor_WithNull_Throws() =>
        Assert.Throws<ArgumentException>(() => new TrackImporterChain([null!]));

    private sealed class FakeImporter(string name, Func<string, bool> canImport) : ITrackImporter
    {
        public List<string> Imported { get; } = [];

        public bool CanImport(string source) => canImport(source);

        public Task<TrackImportResult> ImportAsync(string source, CancellationToken cancellationToken = default)
        {
            Imported.Add(source);
            var track = new Track(LocalFileLocation.FromPath($@"C:\{name}.mp3")) { Title = name };
            return Task.FromResult(TrackImportResult.FromTracks([track]));
        }
    }
}
