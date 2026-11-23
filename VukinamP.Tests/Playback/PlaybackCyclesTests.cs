using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Playlists;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class PlaybackCyclesTests
{
    private static readonly Track Shared = Song("Shared");
    private static readonly Track A1 = Song("A1");
    private static readonly Track B1 = Song("B1");

    private static readonly Playlist ListA = PlaylistOf("A", Shared, A1);
    private static readonly Playlist ListB = PlaylistOf("B", B1, Shared);
    private static readonly Playlist ListC = PlaylistOf("C", Song("C1"));
    private static readonly PlaylistSet Set = new([ListA, ListB, ListC]);

    [Fact]
    public void GetCycle_UnknownPlaylist_IsEmpty()
    {
        Assert.Same(PlaylistCycle.Empty, PlaybackCycles.Empty.GetCycle(PlaylistId.New()));
    }

    [Fact]
    public void MarkPlayed_SharedTrack_CountsAsPlayedInEveryPlaylistContainingIt()
    {
        var cycles = PlaybackCycles.Empty.MarkPlayed(Shared.Id, Set, pickedFrom: ListA.Id);

        Assert.True(cycles.GetCycle(ListA.Id).IsPlayed(Shared.Id));
        Assert.True(cycles.GetCycle(ListB.Id).IsPlayed(Shared.Id));
        Assert.True(cycles.GetCycle(ListC.Id).IsEmpty);
    }

    [Fact]
    public void MarkPlayed_PickedFrom_MovesAnchorOnlyInSourcePlaylist()
    {
        var cycles = PlaybackCycles.Empty
            .MarkPlayed(B1.Id, Set, pickedFrom: ListB.Id)
            .MarkPlayed(Shared.Id, Set, pickedFrom: ListA.Id);

        Assert.Equal(Shared.Id, cycles.GetCycle(ListA.Id).LastPicked);
        Assert.Equal(B1.Id, cycles.GetCycle(ListB.Id).LastPicked);
    }

    [Fact]
    public void MarkPlayed_WithoutSource_DoesNotMoveAnyAnchor()
    {
        var cycles = PlaybackCycles.Empty.MarkPlayed(Shared.Id, Set);

        Assert.True(cycles.GetCycle(ListA.Id).IsPlayed(Shared.Id));
        Assert.Null(cycles.GetCycle(ListA.Id).LastPicked);
        Assert.Null(cycles.GetCycle(ListB.Id).LastPicked);
    }

    [Fact]
    public void MarkPlayed_AddsTrackToRecent()
    {
        var cycles = PlaybackCycles.Empty
            .MarkPlayed(A1.Id, Set, pickedFrom: ListA.Id)
            .MarkPlayed(B1.Id, Set, pickedFrom: ListB.Id);

        Assert.Equal<TrackId>([A1.Id, B1.Id], cycles.Recent.Items);
    }

    [Fact]
    public void MarkPlayed_TrackOutsideAllPlaylists_OnlyUpdatesRecent()
    {
        var outsider = Song("Outsider");

        var cycles = PlaybackCycles.Empty.MarkPlayed(outsider.Id, Set);

        Assert.Empty(cycles.Cycles);
        Assert.Equal<TrackId>([outsider.Id], cycles.Recent.Items);
    }

    [Fact]
    public void MarkPlayed_SourceWithoutTrack_Throws()
    {
        Assert.Throws<ArgumentException>(() => PlaybackCycles.Empty.MarkPlayed(A1.Id, Set, pickedFrom: ListB.Id));
        Assert.Throws<ArgumentException>(() => PlaybackCycles.Empty.MarkPlayed(A1.Id, Set, pickedFrom: PlaylistId.New()));
    }

    [Fact]
    public void MarkPlayed_DoesNotChangeOriginal()
    {
        var original = PlaybackCycles.Empty;

        _ = original.MarkPlayed(A1.Id, Set, pickedFrom: ListA.Id);

        Assert.Empty(original.Cycles);
        Assert.Equal(0, original.Recent.Count);
    }

    [Fact]
    public void RestartCycle_ClearsOnlyThatPlaylist()
    {
        var cycles = PlaybackCycles.Empty
            .MarkPlayed(A1.Id, Set, pickedFrom: ListA.Id)
            .MarkPlayed(B1.Id, Set, pickedFrom: ListB.Id);

        var restarted = cycles.RestartCycle(ListA.Id);

        Assert.True(restarted.GetCycle(ListA.Id).IsEmpty);
        Assert.True(restarted.GetCycle(ListB.Id).IsPlayed(B1.Id));
        Assert.Same(cycles.Recent, restarted.Recent);
    }

    [Fact]
    public void RestartAll_ClearsEveryCycleButKeepsRecent()
    {
        var cycles = PlaybackCycles.Empty
            .MarkPlayed(A1.Id, Set, pickedFrom: ListA.Id)
            .MarkPlayed(B1.Id, Set, pickedFrom: ListB.Id);

        var restarted = cycles.RestartAll();

        Assert.Empty(restarted.Cycles);
        Assert.Equal<TrackId>([A1.Id, B1.Id], restarted.Recent.Items);
    }

    [Fact]
    public void Reconcile_RemovedPlaylist_LosesItsState()
    {
        var cycles = PlaybackCycles.Empty.MarkPlayed(B1.Id, Set, pickedFrom: ListB.Id);

        var reconciled = cycles.Reconcile(Set.Remove(ListB.Id));

        Assert.False(reconciled.Cycles.ContainsKey(ListB.Id));
    }

    [Fact]
    public void Reconcile_AddedPlaylist_StartsWithEmptyCycle()
    {
        var cycles = PlaybackCycles.Empty.MarkPlayed(A1.Id, Set, pickedFrom: ListA.Id);
        var added = PlaylistOf("Nova", A1, Song("N1"));

        var reconciled = cycles.Reconcile(Set.Add(added));

        Assert.True(reconciled.GetCycle(added.Id).IsEmpty);
        Assert.True(reconciled.GetCycle(ListA.Id).IsPlayed(A1.Id));
    }

    [Fact]
    public void Reconcile_RemovedTrack_IsDroppedSoReaddedTrackIsUnplayed()
    {
        var cycles = PlaybackCycles.Empty.MarkPlayed(A1.Id, Set, pickedFrom: ListA.Id);

        var withoutA1 = Set.Replace(ListA.Remove(A1.Id));
        cycles = cycles.Reconcile(withoutA1);
        var readded = withoutA1.Replace(ListA);
        cycles = cycles.Reconcile(readded);

        Assert.False(cycles.GetCycle(ListA.Id).IsPlayed(A1.Id));
        Assert.False(cycles.Cycles.ContainsKey(ListA.Id));
    }

    [Fact]
    public void Reconcile_ReorderedTracksAndPlaylists_KeepsSameInstance()
    {
        var cycles = PlaybackCycles.Empty.MarkPlayed(A1.Id, Set, pickedFrom: ListA.Id);

        var reordered = Set.Replace(ListA.Move(0, 1)).Move(0, 2);

        Assert.Same(cycles, cycles.Reconcile(reordered));
        Assert.Same(cycles, cycles.Reconcile(Set));
    }

    [Fact]
    public void Constructor_DropsEmptyCycles()
    {
        var id = PlaylistId.New();

        var cycles = new PlaybackCycles([new(id, PlaylistCycle.Empty)], RecentTracks.Empty);

        Assert.Empty(cycles.Cycles);
    }

    [Fact]
    public void Constructor_InvalidEntries_Throw()
    {
        var id = PlaylistId.New();
        var cycle = PlaylistCycle.Empty.MarkPlayed(A1.Id, picked: true);

        Assert.Throws<ArgumentException>(() => new PlaybackCycles([new(default, cycle)], RecentTracks.Empty));
        Assert.Throws<ArgumentException>(() => new PlaybackCycles([new(id, cycle), new(id, cycle)], RecentTracks.Empty));
        Assert.Throws<ArgumentException>(() => new PlaybackCycles([new(id, null!)], RecentTracks.Empty));
    }
}
