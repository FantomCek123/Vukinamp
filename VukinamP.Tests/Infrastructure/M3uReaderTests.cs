using System.Text;
using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Infrastructure.Playlists.M3u;
using VukinamP.Playback.Playlists;

namespace VukinamP.Tests.Infrastructure;

public sealed class M3uReaderTests
{
    private const string BaseDirectory = @"C:\Music\Lists";
    private const string FallbackName = "Rezervno";
    private const string VideoId = "dQw4w9WgXcQ";

    private readonly M3uReader _reader = new(M3uLocationCodecs.CreateDefault());

    private Task<M3uReadResult> ReadAsync(params string[] lines) =>
        _reader.ReadAsync(new StringReader(string.Join("\r\n", lines)), BaseDirectory, FallbackName);

    private static string PathOf(Track track) => Assert.IsType<LocalFileLocation>(track.Location).Path;

    [Fact]
    public async Task ReadAsync_AbsolutePath_GivesLocalFile()
    {
        var result = await ReadAsync(@"D:\Other\Song.mp3");

        Assert.Equal(@"D:\Other\Song.mp3", PathOf(Assert.Single(result.Tracks)));
    }

    [Theory]
    [InlineData(@"Rock\Song.mp3", @"C:\Music\Lists\Rock\Song.mp3")]
    [InlineData(@"..\Song.mp3", @"C:\Music\Song.mp3")]
    [InlineData("Rock/Song.mp3", @"C:\Music\Lists\Rock\Song.mp3")]
    public async Task ReadAsync_RelativePath_ResolvesAgainstBaseDirectory(string entry, string expected)
    {
        var result = await ReadAsync(entry);

        Assert.Equal(expected, PathOf(Assert.Single(result.Tracks)));
    }

    // Plejliste sačuvane dok se program zvao VuknamP imaju staru oznaku prvobitnog mesta; čita se isto kao nova.
    [Fact]
    public async Task ReadAsync_LegacyAddedPosition_ReadsLikeNewOne()
    {
        var current = await ReadAsync("#VUKINAMP-ADDED:1", @"C:.mp3", "#VUKINAMP-ADDED:0", @"C:.mp3");
        var legacy = await ReadAsync("#VUKNAMP-ADDED:1", @"C:.mp3", "#VUKNAMP-ADDED:0", @"C:.mp3");

        Assert.NotEmpty(current.AddedOrder);
        Assert.Equal(current.AddedOrder, legacy.AddedOrder);
        Assert.Equal(2, legacy.Tracks.Count);
    }

    [Fact]
    public async Task ReadAsync_FileUri_GivesLocalFile()
    {
        var result = await ReadAsync("file:///C:/Music/My%20Song.mp3");

        Assert.Equal(@"C:\Music\My Song.mp3", PathOf(Assert.Single(result.Tracks)));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=" + VideoId)]
    [InlineData("https://youtu.be/" + VideoId + "?si=abc")]
    [InlineData("youtube.com/watch?v=" + VideoId + "&list=PL123")]
    [InlineData("https://music.youtube.com/watch?v=" + VideoId)]
    public async Task ReadAsync_YouTubeUrl_GivesYouTubeLocation(string entry)
    {
        var result = await ReadAsync(entry);

        var location = Assert.IsType<YouTubeLocation>(Assert.Single(result.Tracks).Location);
        Assert.Equal(VideoId, location.VideoId);
    }

    [Fact]
    public async Task ReadAsync_UnsupportedUrl_IsSkippedWithLineNumber()
    {
        var result = await ReadAsync(
            "#EXTM3U",
            @"C:\Music\A.mp3",
            "http://radio.example.com/stream",
            "https://www.youtube.com/watch?v=short");

        Assert.Single(result.Tracks);
        Assert.Equal(
            [new M3uSkippedEntry(3, "http://radio.example.com/stream"), new M3uSkippedEntry(4, "https://www.youtube.com/watch?v=short")],
            result.SkippedEntries);
    }

    [Fact]
    public async Task ReadAsync_ExtInf_SetsDurationArtistAndTitle()
    {
        var result = await ReadAsync("#EXTINF:215,Queen - Bohemian Rhapsody", @"C:\Music\A.mp3");

        var track = Assert.Single(result.Tracks);
        Assert.Equal(TimeSpan.FromSeconds(215), track.Duration);
        Assert.Equal("Queen", track.Artist);
        Assert.Equal("Bohemian Rhapsody", track.Title);
    }

    [Fact]
    public async Task ReadAsync_ExtInfWithoutArtist_SetsOnlyTitle()
    {
        var result = await ReadAsync("#EXTINF:12.5,Samo naslov", @"C:\Music\A.mp3");

        var track = Assert.Single(result.Tracks);
        Assert.Equal(TimeSpan.FromSeconds(12.5), track.Duration);
        Assert.Equal(string.Empty, track.Artist);
        Assert.Equal("Samo naslov", track.Title);
    }

    [Fact]
    public async Task ReadAsync_ExtInfUnknownDuration_GivesNullDuration()
    {
        var result = await ReadAsync("#EXTINF:-1,Naslov", @"C:\Music\A.mp3");

        var track = Assert.Single(result.Tracks);
        Assert.Null(track.Duration);
        Assert.Equal("Naslov", track.Title);
    }

    [Fact]
    public async Task ReadAsync_ExtInfInvalidDuration_KeepsTrackWithoutMetadata()
    {
        var result = await ReadAsync("#EXTINF:abc,Naslov", @"C:\Music\A.mp3");

        var track = Assert.Single(result.Tracks);
        Assert.Null(track.Duration);
        Assert.Equal(string.Empty, track.Title);
    }

    [Fact]
    public async Task ReadAsync_ExtInfTitleWithComma_KeepsWholeTitle()
    {
        var result = await ReadAsync("#EXTINF:10,Hello, World", @"C:\Music\A.mp3");

        Assert.Equal("Hello, World", Assert.Single(result.Tracks).Title);
    }

    [Fact]
    public async Task ReadAsync_ExtInfAttributesWithComma_AreIgnored()
    {
        var result = await ReadAsync("#EXTINF:-1 tvg-name=\"a,b\" group-title=\"x\",Naslov", @"C:\Music\A.mp3");

        Assert.Equal("Naslov", Assert.Single(result.Tracks).Title);
    }

    [Fact]
    public async Task ReadAsync_ExtInf_AppliesOnlyToNextEntry()
    {
        var result = await ReadAsync("#EXTINF:10,Prva", @"C:\Music\A.mp3", @"C:\Music\B.mp3");

        Assert.Equal("Prva", result.Tracks[0].Title);
        Assert.Equal(string.Empty, result.Tracks[1].Title);
        Assert.Null(result.Tracks[1].Duration);
    }

    [Fact]
    public async Task ReadAsync_PlaylistDirective_SetsName()
    {
        var result = await ReadAsync("#EXTM3U", "#PLAYLIST: Moja lista ", @"C:\Music\A.mp3");

        Assert.Equal("Moja lista", result.Name);
    }

    [Fact]
    public async Task ReadAsync_WithoutPlaylistDirective_UsesFallbackName()
    {
        var result = await ReadAsync(@"C:\Music\A.mp3");

        Assert.Equal(FallbackName, result.Name);
    }

    [Fact]
    public async Task ReadAsync_IgnoresBlankLinesCommentsAndMissingHeader()
    {
        var result = await ReadAsync("", "   ", "# komentar", "#EXTGRP:Grupa", @"  C:\Music\A.mp3  ", "");

        Assert.Equal(@"C:\Music\A.mp3", PathOf(Assert.Single(result.Tracks)));
        Assert.Empty(result.SkippedEntries);
    }

    [Fact]
    public async Task ReadAsync_Duplicates_AreDroppedByPlaylist()
    {
        var result = await ReadAsync(@"C:\Music\A.mp3", @"c:\music\a.mp3", "https://youtu.be/" + VideoId, "https://www.youtube.com/watch?v=" + VideoId);

        Assert.Equal(4, result.Tracks.Count);
        Assert.Equal(2, new Playlist(PlaylistId.New(), result.Name, result.Tracks).Count);
    }

    [Fact]
    public async Task ReadAsync_RelativeBaseDirectory_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _reader.ReadAsync(new StringReader(string.Empty), "Music", FallbackName));
    }

    [Fact]
    public async Task ReadAsync_CanceledToken_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _reader.ReadAsync(new StringReader(@"C:\Music\A.mp3"), BaseDirectory, FallbackName, cancellation.Token));
    }

    [Fact]
    public async Task ReadFileAsync_Utf8WithBom_ReadsCyrillicAndResolvesAgainstFileFolder()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("Домаће.m3u8");
        var content = "#EXTM3U\r\n#EXTINF:180,Рибља Чорба - Лутка са насловне стране\r\nМузика\\песма.mp3\r\n";
        await File.WriteAllTextAsync(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var result = await _reader.ReadFileAsync(path);

        var track = Assert.Single(result.Tracks);
        Assert.Equal("Домаће", result.Name);
        Assert.Equal("Рибља Чорба", track.Artist);
        Assert.Equal("Лутка са насловне стране", track.Title);
        Assert.Equal(temp.Combine("Музика", "песма.mp3"), PathOf(track));
    }

    [Fact]
    public async Task ReadFileAsync_BomBeforeHeader_IsNotSkippedEntry()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("lista.m3u");
        await File.WriteAllTextAsync(path, "#EXTM3U\r\nA.mp3\r\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var result = await _reader.ReadFileAsync(path);

        Assert.Empty(result.SkippedEntries);
        Assert.Single(result.Tracks);
    }

    [Fact]
    public async Task ReadFileAsync_RelativePath_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _reader.ReadFileAsync("lista.m3u"));
    }

    [Fact]
    public void Constructor_NoCodecs_Throws()
    {
        Assert.Throws<ArgumentException>(() => new M3uReader([]));
    }
}
