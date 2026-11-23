using VukinamP.Core.Tracks;
using VukinamP.Playback.History;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.Playback.Selection;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class TrackSelectionTests
{
    private static readonly Track A = Song("A");
    private static readonly Track B = Song("B");

    [Fact]
    public void NewTrack_RecordsHistoryOnlyInSuccessState()
    {
        var consumed = TrackSelectionState.Empty with { History = PlaybackHistory.Empty.Record(A) };

        var selection = TrackSelection.NewTrack(B, TrackSelectionSource.Auto, consumed);

        Assert.Same(B, selection.State.History.Current);
        Assert.Same(consumed, selection.StateAfterFailure);
        Assert.Same(A, selection.StateAfterFailure.History.Current);
    }

    [Theory]
    [InlineData(TrackSelectionSource.None)]
    [InlineData(TrackSelectionSource.HistoryBack)]
    [InlineData(TrackSelectionSource.HistoryForward)]
    public void NewTrack_WrongSource_Throws(TrackSelectionSource source)
    {
        Assert.Throws<ArgumentException>(() => TrackSelection.NewTrack(A, source, TrackSelectionState.Empty));
    }

    [Fact]
    public void FromHistory_UsesCurrentEntry_SameStateForBothOutcomes()
    {
        var moved = TrackSelectionState.Empty with { History = new PlaybackHistory([A, B], position: 0) };

        var selection = TrackSelection.FromHistory(TrackSelectionSource.HistoryBack, moved);

        Assert.Same(A, selection.Track);
        Assert.Same(moved, selection.State);
        Assert.Same(moved, selection.StateAfterFailure);
    }

    [Fact]
    public void FromHistory_EmptyHistory_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => TrackSelection.FromHistory(TrackSelectionSource.HistoryBack, TrackSelectionState.Empty));
    }

    [Theory]
    [InlineData(TrackSelectionSource.Queue)]
    [InlineData(TrackSelectionSource.Auto)]
    [InlineData(TrackSelectionSource.Manual)]
    public void FromHistory_WrongSource_Throws(TrackSelectionSource source)
    {
        var moved = TrackSelectionState.Empty with { History = PlaybackHistory.Empty.Record(A) };

        Assert.Throws<ArgumentException>(() => TrackSelection.FromHistory(source, moved));
    }

    [Fact]
    public void Nothing_HasNoTrack()
    {
        var selection = TrackSelection.Nothing(TrackSelectionState.Empty);

        Assert.False(selection.HasTrack);
        Assert.Equal(TrackSelectionSource.None, selection.Source);
        Assert.Same(TrackSelectionState.Empty, selection.StateAfterFailure);
    }

    [Fact]
    public void State_NullParts_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => TrackSelectionState.Empty with { Queue = null! });
        Assert.Throws<ArgumentNullException>(() => TrackSelectionState.Empty with { History = null! });
        Assert.Throws<ArgumentNullException>(() => TrackSelectionState.Empty with { Cycles = null! });
        Assert.Throws<ArgumentNullException>(() => TrackSelectionState.Empty with { Credits = null! });
    }

    [Fact]
    public void State_Reconcile_DropsRemovedTracksFromCycles_KeepsQueueAndHistory()
    {
        var list = PlaylistOf("L", A, B);
        var set = new PlaylistSet([list]);
        var state = TrackSelectionState.Empty with
        {
            Queue = new PlayQueue([B]),
            History = PlaybackHistory.Empty.Record(B),
            Cycles = PlaybackCycles.Empty.MarkPlayed(B.Id, set, list.Id),
        };

        var reconciled = state.Reconcile(set.Replace(list.Remove(B.Id)));

        Assert.False(reconciled.Cycles.GetCycle(list.Id).IsPlayed(B.Id));
        Assert.Same(state.Queue, reconciled.Queue);
        Assert.Same(state.History, reconciled.History);
    }

    [Fact]
    public void State_Reconcile_NoChange_ReturnsSameInstance()
    {
        var set = new PlaylistSet([PlaylistOf("L", A)]);

        Assert.Same(TrackSelectionState.Empty, TrackSelectionState.Empty.Reconcile(set));
    }
}
