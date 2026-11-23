using VukinamP.Core.Tracks;
using VukinamP.Playback.History;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class PlaybackHistoryTests
{
    private static readonly Track A = Song("A");
    private static readonly Track B = Song("B");
    private static readonly Track C = Song("C");
    private static readonly Track D = Song("D");

    private static PlaybackHistory Played(params Track[] tracks) =>
        tracks.Aggregate(PlaybackHistory.Empty, (history, track) => history.Record(track));

    private static List<string> Titles(PlaybackHistory history) => [.. history.Entries.Select(Title)];

    [Fact]
    public void Empty_HasNoCurrent_AndCannotMove()
    {
        var history = PlaybackHistory.Empty;

        Assert.Null(history.Current);
        Assert.Equal(PlaybackHistory.NoPosition, history.Position);
        Assert.False(history.CanGoBack);
        Assert.False(history.CanGoForward);
    }

    [Fact]
    public void Record_AppendsAndBecomesCurrent()
    {
        var history = Played(A, B, C);

        Assert.Equal(["A", "B", "C"], Titles(history));
        Assert.Same(C, history.Current);
        Assert.True(history.CanGoBack);
        Assert.False(history.CanGoForward);
    }

    [Fact]
    public void MoveBack_ThenMoveForward_WalksThroughHistory()
    {
        var back = Played(A, B, C).MoveBack().MoveBack();

        Assert.Same(A, back.Current);
        Assert.False(back.CanGoBack);
        Assert.True(back.CanGoForward);

        var forward = back.MoveForward();
        Assert.Same(B, forward.Current);
    }

    [Fact]
    public void Record_AfterMoveBack_DropsForwardHistory()
    {
        var history = Played(A, B, C).MoveBack().MoveBack().Record(D);

        Assert.Equal(["A", "D"], Titles(history));
        Assert.Same(D, history.Current);
        Assert.False(history.CanGoForward);
    }

    [Fact]
    public void Record_SameAsCurrent_DoesNotAddEntry()
    {
        var history = Played(A, B).Record(B);

        Assert.Equal(["A", "B"], Titles(history));
        Assert.Equal(1, history.Position);
    }

    [Fact]
    public void Record_SameAsCurrent_RefreshesTrackData()
    {
        var withTitle = B with { Title = "Naslov iz metapodataka" };

        var history = Played(A, B).Record(withTitle);

        Assert.Same(withTitle, history.Current);
    }

    [Fact]
    public void Record_SameAsCurrentAfterMoveBack_DropsForwardHistory()
    {
        var history = Played(A, B, C).MoveBack().Record(B);

        Assert.Equal(["A", "B"], Titles(history));
        Assert.False(history.CanGoForward);
    }

    [Fact]
    public void Record_SameTrackLater_IsAddedAgain()
    {
        Assert.Equal(["A", "B", "A"], Titles(Played(A, B, A)));
    }

    [Fact]
    public void Record_OverCapacity_DropsOldest()
    {
        var tracks = Songs("S", PlaybackHistory.Capacity + 5);

        var history = Played(tracks);

        Assert.Equal(PlaybackHistory.Capacity, history.Count);
        Assert.Same(tracks[5], history.Entries[0]);
        Assert.Same(tracks[^1], history.Current);
        Assert.Equal(PlaybackHistory.Capacity - 1, history.Position);
    }

    [Fact]
    public void MoveBack_AtStart_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Played(A).MoveBack());
        Assert.Throws<InvalidOperationException>(() => PlaybackHistory.Empty.MoveBack());
    }

    [Fact]
    public void MoveForward_AtEnd_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Played(A, B).MoveForward());
    }

    [Fact]
    public void Constructor_RestoresEntriesAndPosition()
    {
        var history = new PlaybackHistory([A, B, C], position: 1);

        Assert.Equal(["A", "B", "C"], Titles(history));
        Assert.Same(B, history.Current);
        Assert.True(history.CanGoForward);
    }

    [Fact]
    public void Constructor_EmptyWithNoPosition_IsEmpty()
    {
        var history = new PlaybackHistory([], PlaybackHistory.NoPosition);

        Assert.True(history.IsEmpty);
        Assert.Null(history.Current);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void Constructor_PositionOutOfRange_Throws(int position)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlaybackHistory([A, B, C], position));
    }

    [Fact]
    public void Constructor_EmptyWithPosition_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlaybackHistory([], 0));
    }

    [Fact]
    public void Constructor_NullEntry_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PlaybackHistory([A, null!], 0));
    }

    [Fact]
    public void Constructor_OverCapacity_DropsOldestAndKeepsCurrent()
    {
        const int Extra = 3;
        var tracks = Songs("S", PlaybackHistory.Capacity + Extra);

        var history = new PlaybackHistory(tracks, position: Extra + 10);

        Assert.Equal(PlaybackHistory.Capacity, history.Count);
        Assert.Same(tracks[Extra], history.Entries[0]);
        Assert.Same(tracks[Extra + 10], history.Current);
    }

    [Fact]
    public void Constructor_OverCapacity_PositionInDroppedPart_GoesToOldestKept()
    {
        var tracks = Songs("S", PlaybackHistory.Capacity + 3);

        var history = new PlaybackHistory(tracks, position: 1);

        Assert.Equal(0, history.Position);
        Assert.Same(tracks[3], history.Current);
    }
}
