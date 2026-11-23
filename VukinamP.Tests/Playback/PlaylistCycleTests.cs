using VukinamP.Core.Tracks;
using VukinamP.Playback.Ordering;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class PlaylistCycleTests
{
    private static readonly Track A = Song("A");
    private static readonly Track B = Song("B");
    private static readonly Track C = Song("C");

    [Fact]
    public void Empty_HasNothingPlayedAndNoAnchor()
    {
        var cycle = PlaylistCycle.Empty;

        Assert.True(cycle.IsEmpty);
        Assert.Empty(cycle.Played);
        Assert.Null(cycle.LastPicked);
        Assert.False(cycle.IsPlayed(A.Id));
    }

    [Fact]
    public void MarkPlayed_Picked_AddsTrackAndMovesAnchor()
    {
        var cycle = PlaylistCycle.Empty.MarkPlayed(A.Id, picked: true).MarkPlayed(B.Id, picked: true);

        Assert.True(cycle.IsPlayed(A.Id));
        Assert.True(cycle.IsPlayed(B.Id));
        Assert.Equal(B.Id, cycle.LastPicked);
    }

    [Fact]
    public void MarkPlayed_NotPicked_KeepsAnchor()
    {
        var cycle = PlaylistCycle.Empty.MarkPlayed(A.Id, picked: true).MarkPlayed(B.Id, picked: false);

        Assert.True(cycle.IsPlayed(B.Id));
        Assert.Equal(A.Id, cycle.LastPicked);
    }

    [Fact]
    public void MarkPlayed_AlreadyPlayedWithoutPick_ReturnsSameInstance()
    {
        var cycle = PlaylistCycle.Empty.MarkPlayed(A.Id, picked: true);

        Assert.Same(cycle, cycle.MarkPlayed(A.Id, picked: false));
        Assert.Same(cycle, cycle.MarkPlayed(A.Id, picked: true));
    }

    [Fact]
    public void MarkPlayed_DoesNotChangeOriginal()
    {
        var original = PlaylistCycle.Empty.MarkPlayed(A.Id, picked: true);

        _ = original.MarkPlayed(B.Id, picked: true);

        Assert.False(original.IsPlayed(B.Id));
        Assert.Equal(A.Id, original.LastPicked);
    }

    [Fact]
    public void HasUnplayed_TrueUntilEveryTrackIsPlayed()
    {
        var playlist = PlaylistOf("Lista", A, B);
        var cycle = PlaylistCycle.Empty;

        Assert.True(cycle.HasUnplayed(playlist));

        cycle = cycle.MarkPlayed(A.Id, picked: true);
        Assert.True(cycle.HasUnplayed(playlist));

        cycle = cycle.MarkPlayed(B.Id, picked: true);
        Assert.False(cycle.HasUnplayed(playlist));
    }

    [Fact]
    public void HasUnplayed_EmptyPlaylist_IsFalse()
    {
        Assert.False(PlaylistCycle.Empty.HasUnplayed(PlaylistOf("Prazna")));
    }

    [Fact]
    public void HasUnplayed_IgnoresPlayedTracksThatAreNotInPlaylist()
    {
        var cycle = PlaylistCycle.Empty.MarkPlayed(C.Id, picked: false);

        Assert.True(cycle.HasUnplayed(PlaylistOf("Lista", A)));
    }

    [Fact]
    public void Reconcile_RemovedTrack_IsDroppedFromPlayedAndAnchorIsCleared()
    {
        var playlist = PlaylistOf("Lista", A, B, C);
        var cycle = PlaylistCycle.Empty.MarkPlayed(A.Id, picked: true).MarkPlayed(B.Id, picked: true);

        var reconciled = cycle.Reconcile(playlist.Remove(B.Id));

        Assert.True(reconciled.IsPlayed(A.Id));
        Assert.False(reconciled.IsPlayed(B.Id));
        Assert.Null(reconciled.LastPicked);
    }

    [Fact]
    public void Reconcile_ReaddedTrack_IsUnplayed()
    {
        var playlist = PlaylistOf("Lista", A, B);
        var cycle = PlaylistCycle.Empty.MarkPlayed(B.Id, picked: true);

        var withoutB = playlist.Remove(B.Id);
        cycle = cycle.Reconcile(withoutB);
        var readded = withoutB.Add(B);

        Assert.False(cycle.IsPlayed(B.Id));
        Assert.True(cycle.HasUnplayed(readded));
    }

    [Fact]
    public void Reconcile_NoChange_ReturnsSameInstance()
    {
        var playlist = PlaylistOf("Lista", A, B);
        var cycle = PlaylistCycle.Empty.MarkPlayed(A.Id, picked: true);

        Assert.Same(cycle, cycle.Reconcile(playlist));
        Assert.Same(cycle, cycle.Reconcile(playlist.Move(0, 1)));
    }

    [Fact]
    public void Constructor_DuplicatePlayedTracks_Collapse()
    {
        var cycle = new PlaylistCycle([A.Id, A.Id, B.Id], A.Id);

        Assert.Equal(2, cycle.Played.Count);
        Assert.Equal(A.Id, cycle.LastPicked);
    }

    [Fact]
    public void Constructor_EmptyPlayedTrackId_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PlaylistCycle([A.Id, default], null));
    }

    [Fact]
    public void Constructor_EmptyAnchor_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PlaylistCycle([A.Id], default(TrackId)));
    }

    [Fact]
    public void MarkPlayed_EmptyTrackId_Throws()
    {
        Assert.Throws<ArgumentException>(() => PlaylistCycle.Empty.MarkPlayed(default, picked: true));
    }
}
