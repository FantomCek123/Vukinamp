using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;

namespace VukinamP.Tests.Playback;

public sealed class PlaylistSetTests
{
    private static readonly Track Shared = Song("Shared");
    private static readonly Track OnlyInFirst = Song("OnlyInFirst");

    private static readonly Playlist First = new(PlaylistId.New(), "P1", [OnlyInFirst, Shared]);
    private static readonly Playlist Second = new(PlaylistId.New(), "P2", [Song("OnlyInSecond")]);
    private static readonly Playlist Third = new(PlaylistId.New(), "P3", [Shared]);

    private static Track Song(string name) => new(LocalFileLocation.FromPath($@"C:\Music\{name}.mp3"));

    private static string[] Names(PlaylistSet set) => [.. set.Playlists.Select(playlist => playlist.Name)];

    [Fact]
    public void Empty_HasNoPlaylists()
    {
        Assert.True(PlaylistSet.Empty.IsEmpty);
        Assert.Equal(0, PlaylistSet.Empty.Count);
    }

    [Fact]
    public void Constructor_KeepsOrder()
    {
        var set = new PlaylistSet([Second, First, Third]);

        Assert.Equal(["P2", "P1", "P3"], Names(set));
        Assert.Same(First, set[1]);
    }

    [Fact]
    public void Constructor_DuplicateId_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PlaylistSet([First, Second, First.Rename("Kopija")]));
    }

    [Fact]
    public void Constructor_NullPlaylist_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PlaylistSet([First, null!]));
    }

    [Fact]
    public void Queries_FindPlaylistsById()
    {
        var set = new PlaylistSet([First, Second]);

        Assert.True(set.Contains(Second.Id));
        Assert.Equal(1, set.IndexOf(Second.Id));
        Assert.True(set.TryGet(Second.Id, out var found));
        Assert.Same(Second, found);

        Assert.False(set.Contains(Third.Id));
        Assert.Equal(PlaylistSet.NotFoundIndex, set.IndexOf(Third.Id));
        Assert.False(set.TryGet(Third.Id, out _));
    }

    [Fact]
    public void Add_AppendsAndLeavesOriginalUnchanged()
    {
        var original = new PlaylistSet([First]);

        var changed = original.Add(Second);

        Assert.Equal(["P1", "P2"], Names(changed));
        Assert.Equal(["P1"], Names(original));
    }

    [Fact]
    public void Add_DuplicateId_Throws()
    {
        var set = new PlaylistSet([First]);

        Assert.Throws<ArgumentException>(() => set.Add(First.Rename("Kopija")));
    }

    [Fact]
    public void Insert_PutsPlaylistAtIndex()
    {
        var set = new PlaylistSet([First, Third]);

        Assert.Equal(["P1", "P2", "P3"], Names(set.Insert(1, Second)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void Insert_IndexOutOfRange_Throws(int index)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlaylistSet([First]).Insert(index, Second));
    }

    [Fact]
    public void Remove_RemovesPlaylist()
    {
        var set = new PlaylistSet([First, Second, Third]);

        Assert.Equal(["P1", "P3"], Names(set.Remove(Second.Id)));
    }

    [Fact]
    public void Remove_UnknownId_ReturnsSameInstance()
    {
        var set = new PlaylistSet([First]);

        Assert.Same(set, set.Remove(Second.Id));
    }

    [Fact]
    public void Move_PutsPlaylistAtTargetIndex()
    {
        var set = new PlaylistSet([First, Second, Third]);

        Assert.Equal(["P2", "P3", "P1"], Names(set.Move(0, 2)));
        Assert.Equal(["P3", "P1", "P2"], Names(set.Move(2, 0)));
        Assert.Same(set, set.Move(1, 1));
    }

    [Fact]
    public void Move_IndexOutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlaylistSet([First, Second]).Move(0, 2));
    }

    [Fact]
    public void Replace_SwapsPlaylistWithSameId()
    {
        var set = new PlaylistSet([First, Second]);
        var edited = Second.Add(Song("New"));

        var changed = set.Replace(edited);

        Assert.Same(edited, changed[1]);
        Assert.Same(Second, set[1]);
        Assert.Same(changed, changed.Replace(edited));
    }

    [Fact]
    public void Replace_UnknownId_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PlaylistSet([First]).Replace(Second));
    }

    [Fact]
    public void PlaylistsContaining_ReturnsAllPlaylistsWithTrackInOrder()
    {
        var set = new PlaylistSet([First, Second, Third]);

        Assert.Equal(["P1", "P3"], set.PlaylistsContaining(Shared.Id).Select(playlist => playlist.Name));
        Assert.Equal(["P1"], set.PlaylistsContaining(OnlyInFirst.Id).Select(playlist => playlist.Name));
        Assert.Empty(set.PlaylistsContaining(Song("Missing").Id));
    }
}
