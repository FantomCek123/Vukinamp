using VuknamP.Sources.Folders;
using VuknamP.Tests.Infrastructure;

namespace VuknamP.Tests.Sources;

public sealed class PathTrackImporterTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task ImportAsync_FilesAndFolders_InNaturalOrder_SkipsUnsupported()
    {
        var album = _directory.Combine("Album");
        Directory.CreateDirectory(album);
        Touch(Path.Combine(album, "2 b.mp3"), Path.Combine(album, "1 a.flac"), Path.Combine(album, "cover.jpg"));
        Touch("10 single.mp3", "9 single.m4a", "notes.txt");

        var result = await PathTrackImporter.ImportAsync(
        [
            _directory.Combine("10 single.mp3"),
            _directory.Combine("notes.txt"),
            album,
            _directory.Combine("9 single.m4a"),
        ]);

        Assert.Equal(["9 single", "10 single", "1 a", "2 b"], result.Tracks.Select(track => track.Location.DisplayName));
        Assert.Empty(result.UnreadableFolders);
    }

    [Fact]
    public async Task ImportAsync_MissingPathsAndDuplicates_AreIgnored()
    {
        Touch("a.mp3");
        var file = _directory.Combine("a.mp3");

        var result = await PathTrackImporter.ImportAsync([file, file.ToUpperInvariant(), _directory.Combine("missing.mp3"), " "]);

        Assert.Single(result.Tracks);
    }

    [Fact]
    public async Task ImportAsync_Nothing_IsEmpty()
    {
        var result = await PathTrackImporter.ImportAsync([]);

        Assert.Empty(result.Tracks);
        Assert.Empty(result.UnreadableFolders);
    }

    private void Touch(params string[] names)
    {
        foreach (var name in names)
        {
            File.WriteAllBytes(Path.IsPathRooted(name) ? name : _directory.Combine(name), []);
        }
    }
}
