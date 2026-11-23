using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Selection;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class NextTrackSelectorTests
{
    private static readonly PlaybackModes ShuffleOn = new(Shuffle: true, Repeat: false);
    private static readonly PlaybackModes SequentialOnce = new(Shuffle: false, Repeat: false);

    private static NextTrackSelector CreateSelector() =>
        new(new AutoTrackSelector(
            DeficitPlaylistPicker.Instance,
            new ShuffleTrackOrderPolicy(FixedRandom.First),
            SequentialTrackOrderPolicy.Instance));

    /// <summary>Kao kontroler: drži stanje izbora i upisuje ga posle svakog izbora (pesma uvek uspešno krene).</summary>
    private sealed class Player(PlaylistSet playlists, PlaybackModes modes)
    {
        private readonly NextTrackSelector _selector = CreateSelector();

        public Player(Playlist playlist, PlaybackModes modes)
            : this(new PlaylistSet([playlist]), modes)
        {
        }

        public PlaylistSet Playlists { get; } = playlists;

        public TrackSelectionState State { get; set; } = TrackSelectionState.Empty;

        public NextTrackRequest Request =>
            new(Playlists, [.. Enumerable.Repeat(1.0 / Playlists.Count, Playlists.Count)], State, modes);

        public TrackSelection Next() => Commit(_selector.SelectNext(Request, TrackOrderOptions.Default));

        public TrackSelection Prev() => Commit(NextTrackSelector.SelectPrevious(State));

        public TrackSelection Play(Track track, PlaylistId? fromPlaylist = null) =>
            Commit(NextTrackSelector.SelectTrack(Playlists, State, track, fromPlaylist));

        public void Enqueue(params Track[] tracks) => State = State with { Queue = State.Queue.EnqueueRange(tracks) };

        /// <summary>Next dok ima pesama; vraća naslove.</summary>
        public List<string> NextToEnd()
        {
            var titles = new List<string>();
            while (Next().Track is { } track)
            {
                titles.Add(Title(track));
            }

            return titles;
        }

        public List<string> HistoryTitles() => [.. State.History.Entries.Select(Title)];

        private TrackSelection Commit(TrackSelection selection)
        {
            State = selection.State;
            return selection;
        }
    }

    private static string? TitleOf(TrackSelection selection) => selection.Track is { } track ? Title(track) : null;

    [Fact]
    public void Next_QueueHasPriorityOverAutomaticSelection()
    {
        var outsider = Song("X");
        var player = new Player(PlaylistOf("A", 3), SequentialOnce);
        player.Enqueue(outsider);

        var first = player.Next();

        Assert.Same(outsider, first.Track);
        Assert.Equal(TrackSelectionSource.Queue, first.Source);
        Assert.True(player.State.Queue.IsEmpty);

        var second = player.Next();
        Assert.Equal("A1", TitleOf(second));
        Assert.Equal(TrackSelectionSource.Auto, second.Source);
    }

    [Fact]
    public void Next_QueuePlaysInOrder()
    {
        var player = new Player(PlaylistOf("A", 2), SequentialOnce);
        player.Enqueue(Song("X"), Song("Y"));

        Assert.Equal(["X", "Y", "A1", "A2"], player.NextToEnd());
    }

    [Fact]
    public void Next_QueuedTrack_CountsAsPlayedInItsPlaylist_WithoutMovingAnchor()
    {
        var list = PlaylistOf("A", 4);
        var player = new Player(list, SequentialOnce);

        player.Next();
        player.Enqueue(list.Tracks[2]);

        // A3 iz queue-a se računa kao odsvirana, a redni redosled nastavlja posle A1, ne posle A3.
        Assert.Equal(["A3", "A2", "A4"], player.NextToEnd());
    }

    [Fact]
    public void Next_QueuedTrack_IsNotRepeatedInSameShuffleCycle()
    {
        var list = PlaylistOf("A", 3);
        var player = new Player(list, ShuffleOn);
        player.Enqueue(list.Tracks[1]);

        var titles = Enumerable.Range(0, 3).Select(_ => TitleOf(player.Next())).ToList();

        Assert.Equal(["A2", "A1", "A3"], titles);
    }

    [Fact]
    public void Next_QueuedTrackOutsidePlaylists_GoesToRecentOnly()
    {
        var outsider = Song("X");
        var player = new Player(PlaylistOf("A", 2), SequentialOnce);
        player.Enqueue(outsider);

        player.Next();

        Assert.Empty(player.State.Cycles.Cycles);
        Assert.Equal<TrackId>([outsider.Id], player.State.Cycles.Recent.Items);
    }

    [Fact]
    public void Next_NewTracks_AreRecordedInHistory()
    {
        var player = new Player(PlaylistOf("A", 2), SequentialOnce);
        player.Enqueue(Song("X"));

        player.NextToEnd();

        Assert.Equal(["X", "A1", "A2"], player.HistoryTitles());
    }

    [Fact]
    public void Next_AfterPrev_GoesForwardThroughHistory_ThenSelectsNewTrack()
    {
        var player = new Player(PlaylistOf("A", 4), SequentialOnce);
        player.Next();
        player.Next();
        player.Next();

        Assert.Equal("A2", TitleOf(player.Prev()));
        Assert.Equal("A1", TitleOf(player.Prev()));

        var forward1 = player.Next();
        var forward2 = player.Next();
        var fresh = player.Next();

        Assert.Equal(("A2", TrackSelectionSource.HistoryForward), (TitleOf(forward1), forward1.Source));
        Assert.Equal(("A3", TrackSelectionSource.HistoryForward), (TitleOf(forward2), forward2.Source));
        Assert.Equal(("A4", TrackSelectionSource.Auto), (TitleOf(fresh), fresh.Source));
        Assert.Equal(["A1", "A2", "A3", "A4"], player.HistoryTitles());
    }

    [Fact]
    public void Next_QueueBeatsHistoryForward_AndDropsForwardHistory()
    {
        var player = new Player(PlaylistOf("A", 4), SequentialOnce);
        player.Next();
        player.Next();
        player.Next();
        player.Prev();
        player.Enqueue(Song("X"));

        var queued = player.Next();

        Assert.Equal(("X", TrackSelectionSource.Queue), (TitleOf(queued), queued.Source));
        Assert.Equal(["A1", "A2", "X"], player.HistoryTitles());
        Assert.Equal("A4", TitleOf(player.Next()));
    }

    [Fact]
    public void HistoryNavigation_DoesNotChangeQueueCyclesOrCredits()
    {
        var player = new Player(new PlaylistSet([PlaylistOf("A", 3), PlaylistOf("B", 3)]), ShuffleOn);
        player.Next();
        player.Next();
        player.Enqueue(Song("X"));
        var before = player.State;

        player.Prev();
        var afterPrev = player.State;

        Assert.Same(before.Queue, afterPrev.Queue);
        Assert.Same(before.Cycles, afterPrev.Cycles);
        Assert.Same(before.Credits, afterPrev.Credits);
    }

    [Fact]
    public void Prev_Twice_GoesBackTwice()
    {
        var player = new Player(PlaylistOf("A", 3), SequentialOnce);
        player.NextToEnd();

        var first = player.Prev();
        var second = player.Prev();

        Assert.Equal(("A2", TrackSelectionSource.HistoryBack), (TitleOf(first), first.Source));
        Assert.Equal(("A1", TrackSelectionSource.HistoryBack), (TitleOf(second), second.Source));
    }

    [Fact]
    public void Prev_AtStartOfHistory_ReturnsNothing_StateUnchanged()
    {
        var player = new Player(PlaylistOf("A", 3), SequentialOnce);
        player.Next();
        var before = player.State;

        var selection = player.Prev();

        Assert.False(selection.HasTrack);
        Assert.Equal(TrackSelectionSource.None, selection.Source);
        Assert.Same(before, selection.State);
    }

    [Fact]
    public void Prev_EmptyHistory_ReturnsNothing()
    {
        Assert.False(NextTrackSelector.SelectPrevious(TrackSelectionState.Empty).HasTrack);
    }

    [Fact]
    public void Next_AllPlayedWithoutRepeat_ReturnsNothing_HistoryKept()
    {
        var player = new Player(PlaylistOf("A", 2), SequentialOnce);
        player.NextToEnd();

        var selection = player.Next();

        Assert.Equal(TrackSelectionSource.None, selection.Source);
        Assert.Equal(["A1", "A2"], player.HistoryTitles());
    }

    [Fact]
    public void Next_AutomaticSelection_UpdatesCyclesAndCredits()
    {
        var a = PlaylistOf("A", 2);
        var b = PlaylistOf("B", 2);
        var player = new Player(new PlaylistSet([a, b]), ShuffleOn);

        var selection = player.Next();

        Assert.Equal(TrackSelectionSource.Auto, selection.Source);
        Assert.True(player.State.Cycles.GetCycle(a.Id).IsPlayed(selection.Track!.Id));
        Assert.NotEqual(0, player.State.Credits.Count);
    }

    [Fact]
    public void Next_WeightCountMismatch_Throws()
    {
        var request = new NextTrackRequest(
            new PlaylistSet([PlaylistOf("A", 2)]), [0.5, 0.5], TrackSelectionState.Empty, SequentialOnce);

        Assert.Throws<ArgumentException>(() => CreateSelector().SelectNext(request, TrackOrderOptions.Default));
    }

    [Fact]
    public void SelectTrack_FromPlaylist_SequentialContinuesAfterIt()
    {
        var list = PlaylistOf("A", 4);
        var player = new Player(list, SequentialOnce);

        var selection = player.Play(list.Tracks[2], list.Id);

        Assert.Equal(TrackSelectionSource.Manual, selection.Source);
        Assert.Equal(["A4", "A1", "A2"], player.NextToEnd());
    }

    [Fact]
    public void SelectTrack_WithoutPlaylist_MarksPlayedButDoesNotMoveAnchor()
    {
        var list = PlaylistOf("A", 3);
        var player = new Player(list, SequentialOnce);

        player.Play(list.Tracks[1]);

        Assert.Null(player.State.Cycles.GetCycle(list.Id).LastPicked);
        Assert.Equal(["A1", "A3"], player.NextToEnd());
    }

    [Fact]
    public void SelectTrack_TrackInQueue_IsRemovedFromQueue()
    {
        var x = Song("X");
        var y = Song("Y");
        var player = new Player(PlaylistOf("A", 1), SequentialOnce);
        player.Enqueue(x, y);

        player.Play(x);

        Assert.Equal<Track>([y], player.State.Queue.Tracks);
    }

    [Fact]
    public void SelectTrack_AfterPrev_DropsForwardHistory()
    {
        var player = new Player(PlaylistOf("A", 3), SequentialOnce);
        player.NextToEnd();
        player.Prev();
        player.Prev();

        player.Play(Song("X"));

        Assert.Equal(["A1", "X"], player.HistoryTitles());
        Assert.False(player.State.History.CanGoForward);
    }

    [Fact]
    public void SelectTrack_PlaylistWithoutTrack_Throws()
    {
        var list = PlaylistOf("A", 2);
        var player = new Player(list, SequentialOnce);

        Assert.Throws<ArgumentException>(() => player.Play(Song("X"), list.Id));
        Assert.Throws<ArgumentException>(() => player.Play(list.Tracks[0], PlaylistId.New()));
    }
}
