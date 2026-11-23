using VukinamP.Core.Importing;
using VukinamP.Core.Media;
using VukinamP.Sources.Folders;
using VukinamP.Sources.Importing;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources;

public sealed class LocalPathTrackImporterTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    private static LocalPathTrackImporter Importer => LocalPathTrackImporter.Instance;

    [Theory]
    [InlineData(@"C:\Music\a.mp3", true)]
    [InlineData(@"\\server\share\Music", true)]
    [InlineData(@"Music\a.mp3", false)]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", false)]
    [InlineData(" ", false)]
    public void CanImport_OnlyFullLocalPaths(string source, bool expected) =>
        Assert.Equal(expected, Importer.CanImport(source));

    [Fact]
    public async Task ImportAsync_SupportedFile_IsOneTrack()
    {
        Touch("pesma.flac");

        var result = await Importer.ImportAsync(_directory.Combine("pesma.flac"));

        var track = Assert.Single(result.Tracks);
        Assert.Equal(_directory.Combine("pesma.flac"), Assert.IsType<LocalFileLocation>(track.Location).Path);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task ImportAsync_UnsupportedFile_IsReported()
    {
        Touch("notes.txt");

        var result = await Importer.ImportAsync(_directory.Combine("notes.txt"));

        Assert.Empty(result.Tracks);
        Assert.Equal(TrackImportProblem.Unsupported, Assert.Single(result.Issues).Problem);
    }

    [Fact]
    public async Task ImportAsync_MissingPath_IsNotFound()
    {
        var missing = _directory.Combine("missing.mp3");

        var result = await Importer.ImportAsync(missing);

        Assert.Empty(result.Tracks);
        Assert.Equal(new TrackImportIssue(missing, TrackImportProblem.NotFound), Assert.Single(result.Issues));
    }

    [Fact]
    public async Task ImportAsync_Folder_TopLevelSupportedFiles_InNaturalOrder()
    {
        Touch("10 b.mp3", "9 a.m4a", "cover.jpg");
        Directory.CreateDirectory(_directory.Combine("Sub"));
        Touch(Path.Combine("Sub", "1 skip.mp3"));

        var result = await Importer.ImportAsync(_directory.Path);

        Assert.Equal(["9 a", "10 b"], result.Tracks.Select(track => track.Location.DisplayName));
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task ImportAsync_Url_IsUnsupported()
    {
        var result = await Importer.ImportAsync("https://example.com/a.mp3");

        Assert.Equal(TrackImportProblem.Unsupported, Assert.Single(result.Issues).Problem);
    }

    [Fact]
    public async Task Chain_FilesAndFolders_InExplorerOrder_SkipsUnsupported()
    {
        var album = _directory.Combine("Album");
        Directory.CreateDirectory(album);
        Touch(Path.Combine("Album", "2 b.mp3"), Path.Combine("Album", "1 a.flac"), Path.Combine("Album", "cover.jpg"));
        Touch("10 single.mp3", "9 single.m4a", "notes.txt");
        var chain = new TrackImporterChain([Importer]);
        string[] dropped =
        [
            _directory.Combine("10 single.mp3"),
            _directory.Combine("notes.txt"),
            album,
            _directory.Combine("9 single.m4a"),
            _directory.Combine("10 single.mp3").ToUpperInvariant(),
        ];

        var result = await chain.ImportAsync(NaturalFileNameComparer.Instance.OrderPaths(dropped));

        // Ista putanja sa drugim velikim slovima je ista pesma (isti TrackId), pa ostaje jednom.
        Assert.Equal(
            ["9 single", "10 single", "1 a", "2 b"],
            result.Tracks.Select(track => track.Location.DisplayName),
            StringComparer.OrdinalIgnoreCase);
        Assert.Equal([TrackImportProblem.Unsupported], result.Issues.Select(issue => issue.Problem));
    }

    private void Touch(params string[] names)
    {
        foreach (var name in names)
        {
            File.WriteAllBytes(_directory.Combine(name), []);
        }
    }
}
