using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Infrastructure.Playlists.M3u;
using VukinamP.Playback.Playlists;

namespace VukinamP.Tests.Infrastructure;

public sealed class M3uWriterTests
{
    private const string BaseDirectory = @"C:\Music";
    private const string VideoId = "dQw4w9WgXcQ";

    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    private readonly M3uWriter _writer = new(M3uLocationCodecs.CreateDefault());
    private readonly M3uReader _reader = new(M3uLocationCodecs.CreateDefault());

    private static Track Local(string path) => new(LocalFileLocation.FromPath(path));

    private static Playlist WithTracks(params Track[] tracks) => new(PlaylistId.New(), "Lista", tracks);

    private string[] FormatLines(Playlist playlist, string baseDirectory = BaseDirectory) =>
        _writer.Format(playlist, baseDirectory).Split(M3uFormat.LineEnding);

    // Samo redovi sa lokacijama (bez zaglavlja i direktiva).
    private string[] EntryLines(Playlist playlist, string baseDirectory = BaseDirectory) =>
        [.. FormatLines(playlist, baseDirectory).Where(line => line.Length > 0 && line[0] != M3uFormat.CommentPrefix)];

    // Sortirana plejlista posle čuvanja i čitanja i dalje zna redosled kojim su pesme dodate.
    [Fact]
    public async Task SortedPlaylist_RoundTripsOriginalOrder()
    {
        var c = Local(@"C:\Music\c.mp3");
        var a = Local(@"C:\Music\a.mp3");
        var b = Local(@"C:\Music\b.mp3");
        var sorted = PlaylistSorting.Apply(WithTracks(c, a, b), PlaylistSortOrder.FileName, new Random(1), System.Globalization.CultureInfo.InvariantCulture);
        var text = _writer.Format(sorted, BaseDirectory);

        var result = await _reader.ReadAsync(new StringReader(text), BaseDirectory, "Lista");
        var loaded = new Playlist(PlaylistId.New(), result.Name, result.Tracks)
            .WithOriginalOrder(result.AddedOrder.Select(index => result.Tracks[index].Id));

        Assert.Equal(["a.mp3", "b.mp3", "c.mp3"], EntryLines(sorted));
        Assert.Contains("#VUKINAMP-ADDED:0", text, StringComparison.Ordinal);
        Assert.True(loaded.IsSorted);
        Assert.Equal([c.Id, a.Id, b.Id], loaded.OriginalOrder.ToArray());
    }

    [Fact]
    public void UnsortedPlaylist_HasNoOrderLines()
    {
        var text = _writer.Format(WithTracks(Local(@"C:\Music\b.mp3"), Local(@"C:\Music\a.mp3")), BaseDirectory);

        Assert.DoesNotContain(M3uFormat.AddedPositionPrefix, text, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_StartsWithHeaderAndName_AndUsesCrLf()
    {
        var text = _writer.Format(WithTracks(Local(@"C:\Music\A.mp3")).Rename("Moja lista"), BaseDirectory);

        Assert.Equal("#EXTM3U\r\n#PLAYLIST:Moja lista\r\nA.mp3\r\n", text);
    }

    [Theory]
    [InlineData(@"C:\Music\A.mp3", "A.mp3")]
    [InlineData(@"C:\Music\Rock\Live\A.mp3", @"Rock\Live\A.mp3")]
    [InlineData(@"c:\MUSIC\Rock\A.mp3", @"Rock\A.mp3")]
    [InlineData(@"C:\Other\A.mp3", @"C:\Other\A.mp3")]
    [InlineData(@"C:\MusicOld\A.mp3", @"C:\MusicOld\A.mp3")]
    [InlineData(@"D:\Music\A.mp3", @"D:\Music\A.mp3")]
    public void Format_LocalPath_RelativeOnlyInsidePlaylistFolder(string trackPath, string expected)
    {
        Assert.Equal([expected], EntryLines(WithTracks(Local(trackPath))));
    }

    [Fact]
    public void Format_BaseDirectoryIsDriveRoot_WritesRelativePath()
    {
        Assert.Equal([@"Music\A.mp3"], EntryLines(WithTracks(Local(@"C:\Music\A.mp3")), @"C:\"));
    }

    [Fact]
    public void Format_YouTube_WritesCanonicalWatchUrl()
    {
        var track = new Track(YouTubeLocation.FromVideoId(VideoId));

        Assert.Equal(["https://www.youtube.com/watch?v=" + VideoId], EntryLines(WithTracks(track)));
    }

    [Fact]
    public void Format_ExtInf_WritesRoundedSecondsAndArtistTitle()
    {
        var track = Local(@"C:\Music\A.mp3") with
        {
            Artist = "Queen",
            Title = "Bohemian Rhapsody",
            Duration = TimeSpan.FromSeconds(354.6),
        };

        Assert.Contains("#EXTINF:355,Queen - Bohemian Rhapsody", FormatLines(WithTracks(track)));
    }

    [Fact]
    public void Format_ExtInfWithoutDuration_WritesUnknownDuration()
    {
        var track = Local(@"C:\Music\A.mp3") with { Title = "Naslov" };

        Assert.Contains("#EXTINF:-1,Naslov", FormatLines(WithTracks(track)));
    }

    [Fact]
    public void Format_ExtInfWithoutTitle_WritesEmptyTitle()
    {
        var track = Local(@"C:\Music\A.mp3") with { Duration = TimeSpan.FromSeconds(60) };

        Assert.Contains("#EXTINF:60,", FormatLines(WithTracks(track)));
    }

    [Fact]
    public void Format_NoMetadata_WritesNoExtInf()
    {
        var lines = FormatLines(WithTracks(Local(@"C:\Music\A.mp3")));

        Assert.DoesNotContain(lines, line => line.StartsWith(M3uFormat.ExtInfPrefix, StringComparison.Ordinal));
    }

    [Fact]
    public void Format_LineBreaksInTitle_BecomeSpaces()
    {
        var track = Local(@"C:\Music\A.mp3") with { Title = "Prvi\r\nDrugi" };

        Assert.Contains("#EXTINF:-1,Prvi  Drugi", FormatLines(WithTracks(track)));
    }

    [Fact]
    public void Format_UnsupportedLocation_Throws()
    {
        var track = new Track(new UnknownLocation());

        Assert.Throws<NotSupportedException>(() => _writer.Format(WithTracks(track), BaseDirectory));
    }

    [Fact]
    public void Format_RelativeBaseDirectory_Throws()
    {
        Assert.Throws<ArgumentException>(() => _writer.Format(WithTracks(), "Music"));
    }

    [Fact]
    public async Task WriteAsync_WritesSameTextAsFormat()
    {
        var playlist = WithTracks(Local(@"C:\Music\A.mp3") with { Title = "A" });
        using var writer = new StringWriter();

        await _writer.WriteAsync(writer, playlist, BaseDirectory);

        Assert.Equal(_writer.Format(playlist, BaseDirectory), writer.ToString());
    }

    [Fact]
    public async Task WriteFileAsync_WritesUtf8WithoutBom()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("lista.m3u8");
        var playlist = WithTracks(Local(temp.Combine("песма.mp3")) with { Title = "Ćevapi" });

        await _writer.WriteFileAsync(path, playlist);

        var bytes = await File.ReadAllBytesAsync(path);
        Assert.False(bytes.AsSpan().StartsWith(Utf8Bom));
        var text = await File.ReadAllTextAsync(path);
        Assert.Contains("#EXTINF:-1,Ćevapi", text, StringComparison.Ordinal);
        Assert.Contains("песма.mp3", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WriteFileAsync_UnsupportedLocation_DoesNotCreateFile()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("lista.m3u");

        await Assert.ThrowsAsync<NotSupportedException>(
            () => _writer.WriteFileAsync(path, WithTracks(Local(@"C:\Music\A.mp3"), new Track(new UnknownLocation()))));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task RoundTrip_WriteThenRead_KeepsTracksAndMetadata()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("Mix.m3u8");
        var playlist = new Playlist(
            PlaylistId.New(),
            "Moj miks",
            [
                Local(temp.Combine("Rock", "A.mp3")) with { Artist = "Queen", Title = "Bohemian Rhapsody", Duration = TimeSpan.FromSeconds(354) },
                Local(@"D:\Other\B.flac") with { Title = "Samo naslov" },
                Local(temp.Combine("C.wav")),
                new Track(YouTubeLocation.FromVideoId(VideoId)) { Title = "Video, sa zarezom", Duration = TimeSpan.FromSeconds(213) },
            ]);

        await _writer.WriteFileAsync(path, playlist);
        var result = await _reader.ReadFileAsync(path);

        Assert.Equal(playlist.Name, result.Name);
        Assert.Empty(result.SkippedEntries);
        Assert.Equal(playlist.Tracks.Select(track => track.Id), result.Tracks.Select(track => track.Id));
        Assert.Equal(playlist.Tracks.Select(track => track.Title), result.Tracks.Select(track => track.Title));
        Assert.Equal(playlist.Tracks.Select(track => track.Artist), result.Tracks.Select(track => track.Artist));
        Assert.Equal(playlist.Tracks.Select(track => track.Duration), result.Tracks.Select(track => track.Duration));
    }

    [Fact]
    public void Constructor_NoCodecs_Throws()
    {
        Assert.Throws<ArgumentException>(() => new M3uWriter([]));
    }

    private sealed class UnknownLocation : MediaLocation
    {
        public override TrackId Id { get; } = TrackId.Create("unknown", "x");

        public override string DisplayName => "x";
    }
}
