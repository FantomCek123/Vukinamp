using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;

namespace VukinamP.Tests.Playback;

public sealed class PlaylistTests
{
    private static readonly Track A = Song("A");
    private static readonly Track B = Song("B");
    private static readonly Track C = Song("C");

    private static Track Song(string name) => new(LocalFileLocation.FromPath($@"C:\Music\{name}.mp3"));

    private static Playlist WithTracks(params Track[] tracks) => new(PlaylistId.New(), "Lista", tracks);

    private static string[] Titles(Playlist playlist) => [.. playlist.Tracks.Select(track => track.DisplayTitle)];

    [Fact]
    public void Create_GivesEmptyPlaylistWithNewId()
    {
        var playlist = Playlist.Create("Rok");

        Assert.False(playlist.Id.IsEmpty);
        Assert.Equal("Rok", playlist.Name);
        Assert.True(playlist.IsEmpty);
        Assert.Equal(0, playlist.Count);
    }

    [Fact]
    public void Constructor_TrimsName()
    {
        Assert.Equal("Rok", Playlist.Create("  Rok  ").Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() => Playlist.Create(name));
    }

    [Fact]
    public void Constructor_EmptyId_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Playlist(default, "Lista", []));
    }

    [Fact]
    public void Constructor_NullTrack_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Playlist(PlaylistId.New(), "Lista", [A, null!]));
    }

    [Fact]
    public void Constructor_Duplicates_KeepsFirstOccurrence()
    {
        var sameIdOtherCase = new Track(LocalFileLocation.FromPath(@"c:\music\a.mp3")) { Title = "Duplikat" };

        var playlist = WithTracks(A, B, sameIdOtherCase, A);

        Assert.Equal(["A", "B"], Titles(playlist));
    }

    [Fact]
    public void Queries_FindTracksById()
    {
        var playlist = WithTracks(A, B);

        Assert.True(playlist.Contains(B.Id));
        Assert.Equal(1, playlist.IndexOf(B.Id));
        Assert.True(playlist.TryGetTrack(B.Id, out var found));
        Assert.Same(B, found);

        Assert.False(playlist.Contains(C.Id));
        Assert.Equal(Playlist.NotFoundIndex, playlist.IndexOf(C.Id));
        Assert.False(playlist.TryGetTrack(C.Id, out _));
    }

    [Fact]
    public void Add_AppendsAndLeavesOriginalUnchanged()
    {
        var original = WithTracks(A);

        var changed = original.Add(B);

        Assert.Equal(["A", "B"], Titles(changed));
        Assert.Equal(["A"], Titles(original));
        Assert.Equal(original.Id, changed.Id);
        Assert.Equal(1, changed.IndexOf(B.Id));
    }

    [Fact]
    public void Add_ExistingTrack_ReturnsSameInstance()
    {
        var playlist = WithTracks(A, B);

        Assert.Same(playlist, playlist.Add(A));
    }

    [Fact]
    public void AddRange_SkipsExistingAndRepeatedTracks()
    {
        var playlist = WithTracks(A);

        var changed = playlist.AddRange([B, A, B, C]);

        Assert.Equal(["A", "B", "C"], Titles(changed));
    }

    [Fact]
    public void AddRange_NothingNew_ReturnsSameInstance()
    {
        var playlist = WithTracks(A, B);

        Assert.Same(playlist, playlist.AddRange([A, B]));
    }

    [Fact]
    public void Insert_PutsTrackAtIndex()
    {
        var playlist = WithTracks(A, C);

        Assert.Equal(["A", "B", "C"], Titles(playlist.Insert(1, B)));
        Assert.Equal(["A", "C", "B"], Titles(playlist.Insert(2, B)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void Insert_IndexOutOfRange_Throws(int index)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WithTracks(A, B).Insert(index, C));
    }

    [Fact]
    public void Insert_ExistingTrack_ReturnsSameInstance()
    {
        var playlist = WithTracks(A, B);

        Assert.Same(playlist, playlist.Insert(0, B));
    }

    [Fact]
    public void Remove_RemovesTrackAndUpdatesIndex()
    {
        var changed = WithTracks(A, B, C).Remove(A.Id);

        Assert.Equal(["B", "C"], Titles(changed));
        Assert.False(changed.Contains(A.Id));
        Assert.Equal(0, changed.IndexOf(B.Id));
    }

    [Fact]
    public void Remove_UnknownTrack_ReturnsSameInstance()
    {
        var playlist = WithTracks(A);

        Assert.Same(playlist, playlist.Remove(B.Id));
    }

    [Theory]
    [InlineData(0, 2, new[] { "B", "C", "A" })]
    [InlineData(2, 0, new[] { "C", "A", "B" })]
    [InlineData(0, 1, new[] { "B", "A", "C" })]
    public void Move_PutsTrackAtTargetIndex(int from, int to, string[] expected)
    {
        var changed = WithTracks(A, B, C).Move(from, to);

        Assert.Equal(expected, Titles(changed));
        Assert.Equal(to, changed.IndexOf(changed.Tracks[to].Id));
    }

    [Fact]
    public void Move_SameIndex_ReturnsSameInstance()
    {
        var playlist = WithTracks(A, B);

        Assert.Same(playlist, playlist.Move(1, 1));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 2)]
    [InlineData(2, 0)]
    public void Move_IndexOutOfRange_Throws(int from, int to)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WithTracks(A, B).Move(from, to));
    }

    [Fact]
    public void UpdateTrack_ReplacesMetadataInPlace()
    {
        var playlist = WithTracks(A, B, C);
        var renamed = B with { Title = "Nova", Duration = TimeSpan.FromMinutes(3) };

        var changed = playlist.UpdateTrack(renamed);

        Assert.Equal(["A", "Nova", "C"], Titles(changed));
        Assert.Equal(1, changed.IndexOf(B.Id));
        Assert.Equal(["A", "B", "C"], Titles(playlist));
    }

    [Fact]
    public void UpdateTrack_UnknownOrUnchanged_ReturnsSameInstance()
    {
        var playlist = WithTracks(A, B);

        Assert.Same(playlist, playlist.UpdateTrack(C));
        Assert.Same(playlist, playlist.UpdateTrack(B with { }));
    }

    [Fact]
    public void Rename_ChangesNameAndKeepsTracks()
    {
        var playlist = WithTracks(A, B);

        var renamed = playlist.Rename(" Nova ");

        Assert.Equal("Nova", renamed.Name);
        Assert.Equal(playlist.Id, renamed.Id);
        Assert.Equal(["A", "B"], Titles(renamed));
        Assert.True(renamed.Contains(B.Id));
        Assert.Same(renamed, renamed.Rename("Nova"));
    }

    [Fact]
    public void Clear_RemovesAllTracks()
    {
        var cleared = WithTracks(A, B).Clear();

        Assert.True(cleared.IsEmpty);
        Assert.False(cleared.Contains(A.Id));
        Assert.Same(cleared, cleared.Clear());
    }

    [Fact]
    public void SameTrackFromYouTubeAndDisk_AreDifferentTracks()
    {
        var youTube = new Track(YouTubeLocation.FromVideoId("dQw4w9WgXcQ"));

        var playlist = WithTracks(A, youTube);

        Assert.Equal(2, playlist.Count);
    }
}
