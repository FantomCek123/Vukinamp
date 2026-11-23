using VukinamP.Core.Media;
using VukinamP.Sources.Folders;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources;

public sealed class FolderTrackImporterTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task ImportAsync_AddsOnlySupportedFilesFromFolderItself()
    {
        Touch("pesma.mp3", "album.flac", "video.MP4", "zvuk.m4a", "snimak.wav", "sirovi.aac", "omot.jpg", "tekst.txt", "lista.m3u");
        Directory.CreateDirectory(_directory.Combine("Podfolder"));
        Touch(Path.Combine("Podfolder", "skrivena u podfolderu.mp3"));

        var tracks = await FolderTrackImporter.ImportAsync(_directory.Path);

        Assert.Equal(
            ["album", "pesma", "sirovi", "snimak", "video", "zvuk"],
            tracks.Select(track => track.Location.DisplayName));
        Assert.All(tracks, track => Assert.IsType<LocalFileLocation>(track.Location));
    }

    [Fact]
    public async Task ImportAsync_SortsByNumberInNameLikeExplorer()
    {
        Touch("10 - Deseta.mp3", "2 - Druga.mp3", "1 - Prva.mp3", "02 - Dva sa nulom.mp3");

        var tracks = await FolderTrackImporter.ImportAsync(_directory.Path);

        Assert.Equal(
            ["1 - Prva", "2 - Druga", "02 - Dva sa nulom", "10 - Deseta"],
            tracks.Select(track => track.Location.DisplayName));
    }

    [Fact]
    public async Task ImportAsync_SkipsHiddenFiles()
    {
        Touch("vidljiva.mp3", "skrivena.mp3");
        File.SetAttributes(_directory.Combine("skrivena.mp3"), FileAttributes.Hidden);

        var tracks = await FolderTrackImporter.ImportAsync(_directory.Path);

        Assert.Equal(["vidljiva"], tracks.Select(track => track.Location.DisplayName));
    }

    [Fact]
    public async Task ImportAsync_FolderWithoutAudio_ReturnsEmpty()
    {
        Touch("tekst.txt");

        Assert.Empty(await FolderTrackImporter.ImportAsync(_directory.Path));
    }

    [Fact]
    public async Task ImportAsync_MissingFolder_ThrowsDirectoryNotFound() =>
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => FolderTrackImporter.ImportAsync(_directory.Combine("nema")));

    [Fact]
    public async Task ImportAsync_RelativePath_Throws() =>
        await Assert.ThrowsAsync<ArgumentException>(() => FolderTrackImporter.ImportAsync("Muzika"));

    [Fact]
    public async Task ImportAsync_Canceled_Throws()
    {
        Touch("pesma.mp3");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => FolderTrackImporter.ImportAsync(_directory.Path, cancellation.Token));
    }

    private void Touch(params string[] names)
    {
        foreach (var name in names)
        {
            File.WriteAllBytes(_directory.Combine(name), []);
        }
    }
}
