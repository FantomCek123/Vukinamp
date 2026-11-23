using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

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

    [Fact]
    public void RemoveRange_RemovesAllGivenTracks_IgnoresUnknown()
    {
        var result = ListOf(A, B, C).RemoveRange([A.Id, C.Id, Song("X").Id]);

        Assert.Equal(["B"], Titles(result));
        Assert.Equal(0, result.IndexOf(B.Id));
    }

    [Fact]
    public void RemoveRange_NothingToRemove_ReturnsSameInstance()
    {
        var list = ListOf(A, B);

        Assert.Same(list, list.RemoveRange([]));
        Assert.Same(list, list.RemoveRange([C.Id]));
    }

    [Fact]
    public void RemoveRange_Everything_ReturnsEmpty()
    {
        Assert.Same(UniqueTrackList.Empty, ListOf(A, B).RemoveRange([A.Id, B.Id]));
    }

    [Theory]
    [InlineData(0, new[] { "C", "A", "B", "D", "E" })]
    [InlineData(5, new[] { "A", "B", "D", "E", "C" })]
    [InlineData(4, new[] { "A", "B", "D", "C", "E" })]
    public void MoveRange_SingleTrack_GoesBeforeTrackAtInsertIndex(int insertIndex, string[] expected)
    {
        var list = ListOf(A, B, C, Song("D"), Song("E"));

        Assert.Equal(expected, Titles(list.MoveRange([C.Id], insertIndex)));
    }

    [Fact]
    public void MoveRange_Group_KeepsItsListOrder_NotTheOrderOfTheArgument()
    {
        var list = ListOf(A, B, C, Song("D"), Song("E"));

        var result = list.MoveRange([Song("D").Id, A.Id], 5);

        Assert.Equal(["B", "C", "E", "A", "D"], Titles(result));
    }

    [Fact]
    public void MoveRange_InsertIndexAfterMovedTracks_CountsThemAsRemoved()
    {
        var list = ListOf(A, B, C, Song("D"));

        // A i B su ispred mesta 3 (ispred D), pa idu neposredno ispred D.
        Assert.Equal(["C", "A", "B", "D"], Titles(list.MoveRange([A.Id, B.Id], 3)));
    }

    [Fact]
    public void MoveRange_NoChange_ReturnsSameInstance()
    {
        var list = ListOf(A, B, C);

        Assert.Same(list, list.MoveRange([B.Id], 1));
        Assert.Same(list, list.MoveRange([B.Id], 2));
        Assert.Same(list, list.MoveRange([], 0));
        Assert.Same(list, list.MoveRange([Song("X").Id], 0));
    }

    [Fact]
    public void MoveRange_InsertIndexOutOfRange_Throws()
    {
        var list = ListOf(A, B);

        Assert.Throws<ArgumentOutOfRangeException>(() => list.MoveRange([A.Id], -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => list.MoveRange([A.Id], 3));
    }

    [Fact]
    public void MoveRange_RebuildsIndex()
    {
        var result = ListOf(A, B, C).MoveRange([C.Id], 0);

        Assert.Equal(0, result.IndexOf(C.Id));
        Assert.Equal(2, result.IndexOf(B.Id));
    }
}
