using VukinamP.Core.Importing;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;

namespace VukinamP.Tests.Core;

public sealed class TrackImporterExtensionsTests
{
    private static Track Song(string path) => new(LocalFileLocation.FromPath(path));

    [Fact]
    public async Task ImportAsync_Sources_InGivenOrder_WithIssuesMerged()
    {
        var importer = new FakeImporter(source => source switch
        {
            "a" => TrackImportResult.FromTracks([Song(@"C:\a1.mp3"), Song(@"C:\a2.mp3")]),
            "b" => TrackImportResult.Failed("b", TrackImportProblem.NotFound),
            _ => TrackImportResult.FromTracks([Song(@"C:\c.mp3")]),
        });

        var result = await importer.ImportAsync(["a", "b", "c"]);

        Assert.Equal(["a1", "a2", "c"], result.Tracks.Select(track => track.Location.DisplayName));
        var issue = Assert.Single(result.Issues);
        Assert.Equal(new TrackImportIssue("b", TrackImportProblem.NotFound), issue);
    }

    [Fact]
    public async Task ImportAsync_BlankAndRepeatedSources_AreSkipped_SameTrackKeptOnce()
    {
        var importer = new FakeImporter(source => TrackImportResult.FromTracks([Song(@"C:\Music\" + source + ".mp3")]));

        var result = await importer.ImportAsync(["x", " ", "x", "X", ""]);

        // "X" je drugi izvor (kod URL-a bi mogao biti drugi video), ali ista putanja daje isti TrackId.
        Assert.Equal(["x", "X"], importer.Imported);
        Assert.Single(result.Tracks);
    }

    [Fact]
    public async Task ImportAsync_Nothing_IsEmpty()
    {
        var result = await new FakeImporter(_ => TrackImportResult.Empty).ImportAsync([]);

        Assert.Empty(result.Tracks);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task ImportAsync_Cancelled_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new FakeImporter(_ => TrackImportResult.Empty).ImportAsync(["a"], cancellation.Token));
    }

    [Fact]
    public void Result_WithNull_Throws()
    {
        Assert.Throws<ArgumentException>(() => new TrackImportResult([null!], []));
        Assert.Throws<ArgumentException>(() => new TrackImportResult([], [null!]));
    }

    private sealed class FakeImporter(Func<string, TrackImportResult> import) : ITrackImporter
    {
        public List<string> Imported { get; } = [];

        public bool CanImport(string source) => true;

        public Task<TrackImportResult> ImportAsync(string source, CancellationToken cancellationToken = default)
        {
            Imported.Add(source);
            return Task.FromResult(import(source));
        }
    }
}
