using VuknamP.Core.Tracks;
using VuknamP.Playback.Playlists;
using static VuknamP.Tests.Playback.TestTracks;

namespace VuknamP.Tests.Playback;

public sealed class UniqueTrackListTests
{
    private static readonly Track A = Song("A");
    private static readonly Track B = Song("B");
    private static readonly Track C = Song("C");

    private static UniqueTrackList ListOf(params Track[] tracks) => new(tracks);

    private static List<string> Titles(UniqueTrackList list) => [.. list.Items.Select(Title)];

    [Fact]
    public void Constructor_Duplicates_KeepsFirst()
    {
        var renamed = A with { Title = "Drugi naslov" };

        var list = ListOf(A, B, renamed);

        Assert.Equal(["A", "B"], Titles(list));
        Assert.Same(A, list.Items[0]);
    }

    [Fact]
    public void Constructor_NullTrack_Throws()
    {
        Assert.Throws<ArgumentException>(() => ListOf(A, null!));
    }

    [Fact]
    public void Empty_HasNoTracks()
    {
        Assert.True(UniqueTrackList.Empty.IsEmpty);
        Assert.Equal(0, UniqueTrackList.Empty.Count);
        Assert.Equal(UniqueTrackList.NotFoundIndex, UniqueTrackList.Empty.IndexOf(A.Id));
    }

    [Fact]
    public void IndexOf_And_TryGetTrack_FindById()
    {
        var list = ListOf(A, B);

        Assert.Equal(1, list.IndexOf(B.Id));
        Assert.True(list.TryGetTrack(B.Id, out var found));
        Assert.Same(B, found);
        Assert.False(list.TryGetTrack(C.Id, out _));
    }

    [Fact]
    public void Add_ExistingTrack_ReturnsSameInstance()
    {
        var list = ListOf(A);

        Assert.Same(list, list.Add(A));
    }

    [Fact]
    public void AddRange_SkipsExistingAndRepeated()
    {
        var list = ListOf(A).AddRange([B, A, B, C]);

        Assert.Equal(["A", "B", "C"], Titles(list));
    }

    [Fact]
    public void Insert_PutsTrackAtPosition_AndUpdatesIndex()
    {
        var list = ListOf(A, B).Insert(0, C);

        Assert.Equal(["C", "A", "B"], Titles(list));
        Assert.Equal(2, list.IndexOf(B.Id));
    }

    [Fact]
    public void Remove_UnknownTrack_ReturnsSameInstance()
    {
        var list = ListOf(A);

        Assert.Same(list, list.Remove(B.Id));
    }

    [Fact]
    public void RemoveAt_RemovesAndReindexes()
    {
        var list = ListOf(A, B, C).RemoveAt(0);

        Assert.Equal(["B", "C"], Titles(list));
        Assert.Equal(0, list.IndexOf(B.Id));
        Assert.False(list.Contains(A.Id));
    }

    [Fact]
    public void RemoveAt_LastTrack_ReturnsEmpty()
    {
        Assert.Same(UniqueTrackList.Empty, ListOf(A).RemoveAt(0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void RemoveAt_IndexOutOfRange_Throws(int index)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ListOf(A, B).RemoveAt(index));
    }

    [Fact]
    public void Move_ReordersAndReindexes()
    {
        var list = ListOf(A, B, C).Move(0, 2);

        Assert.Equal(["B", "C", "A"], Titles(list));
        Assert.Equal(2, list.IndexOf(A.Id));
    }

    [Fact]
    public void Update_ReplacesTrackInPlace()
    {
        var updated = B with { Title = "Novi naslov" };

        var list = ListOf(A, B, C).Update(updated);

        Assert.Same(updated, list.Items[1]);
        Assert.Equal(1, list.IndexOf(B.Id));
    }

    [Fact]
    public void Update_UnknownOrEqualTrack_ReturnsSameInstance()
    {
        var list = ListOf(A);

        Assert.Same(list, list.Update(B));
        Assert.Same(list, list.Update(A with { }));
    }

    [Fact]
    public void Clear_ReturnsEmpty()
    {
        Assert.Same(UniqueTrackList.Empty, ListOf(A, B).Clear());
    }
}
