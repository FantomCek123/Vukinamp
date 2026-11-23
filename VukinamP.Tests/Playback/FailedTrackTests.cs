using VukinamP.Core.Tracks;
using VukinamP.Playback.Failures;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Selection;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

/// <summary>Neuspele pesme: preskakanje bez upisa u istoriju, ponovni pokušaj u sledećem ciklusu, pauza posle N neuspeha.</summary>
public sealed class FailedTrackTests
{
    private static readonly PlaybackModes ShuffleOn = new(Shuffle: true, Repeat: false);
    private static readonly PlaybackModes SequentialOnce = new(Shuffle: false, Repeat: false);
    private static readonly PlaybackModes SequentialRepeat = new(Shuffle: false, Repeat: true);

    private enum Outcome
    {
        Started,
        Stopped,
        PausedAfterFailures,
    }

    /// <summary>
    /// Kao kontroler: bira sledeću pesmu, neuspelu preskače (upisuje stanje za neuspeh) i pauzira posle
    /// zadatog broja neuspeha zaredom. Pesme iz <paramref name="broken"/> ne mogu da se puste.
    /// </summary>
    private sealed class Player(Playlist playlist, PlaybackModes modes, IEnumerable<Track> broken, TrackFailureOptions options)
    {
        private readonly NextTrackSelector _selector = new(new AutoTrackSelector(
            DeficitPlaylistPicker.Instance,
            new ShuffleTrackOrderPolicy(FixedRandom.First),
            SequentialTrackOrderPolicy.Instance));

        private readonly PlaylistSet _playlists = new([playlist]);
        private readonly HashSet<TrackId> _broken = [.. broken.Select(track => track.Id)];

        public TrackSelectionState State { get; private set; } = TrackSelectionState.Empty;

        public TrackFailureStreak Streak { get; private set; } = TrackFailureStreak.None;

        public List<string> Attempts { get; } = [];

        public List<string> Started { get; } = [];

        public void Repair(Track track) => _broken.Remove(track.Id);

        public void Break(Track track) => _broken.Add(track.Id);

        public void Enqueue(Track track) => State = State with { Queue = State.Queue.Enqueue(track) };

        public Outcome Next() =>
            Advance(() => _selector.SelectNext(new NextTrackRequest(_playlists, [1.0], State, modes), TrackOrderOptions.Default));

        public Outcome Prev() => Advance(() => NextTrackSelector.SelectPrevious(State));

        public List<string> HistoryTitles() => [.. State.History.Entries.Select(Title)];

        private Outcome Advance(Func<TrackSelection> select)
        {
            while (true)
            {
                var selection = select();
                if (selection.Track is not { } track)
                {
                    State = selection.State;
                    return Outcome.Stopped;
                }

                Attempts.Add(Title(track));

                if (!_broken.Contains(track.Id))
                {
                    State = selection.State;
                    Streak = Streak.RecordSuccess();
                    Started.Add(Title(track));
                    return Outcome.Started;
                }

                State = selection.StateAfterFailure;
                Streak = Streak.RecordFailure();
                if (Streak.ShouldPause(options))
                {
                    return Outcome.PausedAfterFailures;
                }
            }
        }
    }

    private static Player Create(Playlist playlist, PlaybackModes modes, IEnumerable<Track> broken, int pauseAfter = TrackFailureOptions.DefaultConsecutiveFailures) =>
        new(playlist, modes, broken, new TrackFailureOptions { PauseAfterConsecutiveFailures = pauseAfter });

    [Fact]
    public void FailedTrack_IsSkippedAndNotRecordedInHistory()
    {
        var list = PlaylistOf("A", 3);
        var player = Create(list, SequentialOnce, [list.Tracks[1]]);

        player.Next();
        var outcome = player.Next();

        Assert.Equal(Outcome.Started, outcome);
        Assert.Equal(["A1", "A2", "A3"], player.Attempts);
        Assert.Equal(["A1", "A3"], player.HistoryTitles());
    }

    [Fact]
    public void Prev_AfterSkippedTrack_GoesToTrackBeforeIt()
    {
        var list = PlaylistOf("A", 3);
        var player = Create(list, SequentialOnce, [list.Tracks[1]]);
        player.Next();
        player.Next();

        player.Prev();

        Assert.Equal("A1", player.Started[^1]);
    }

    [Fact]
    public void FailedTrack_StaysInPlaylist_AndIsRetriedInNextCycle()
    {
        var list = PlaylistOf("A", 3);
        var player = Create(list, SequentialRepeat, [list.Tracks[1]]);

        for (var i = 0; i < 4; i++)
        {
            player.Next();
        }

        Assert.Equal(["A1", "A2", "A3", "A1", "A2", "A3"], player.Attempts);
        Assert.Equal(["A1", "A3", "A1", "A3"], player.Started);
    }

    [Fact]
    public void FailedTrack_WorksAgainInNextCycle_OnceRepaired()
    {
        var list = PlaylistOf("A", 2);
        var broken = list.Tracks[0];
        var player = Create(list, SequentialRepeat, [broken]);
        player.Next();

        player.Repair(broken);
        player.Next();

        Assert.Equal(["A2", "A1"], player.Started);
    }

    [Fact]
    public void FailedQueuedTrack_IsConsumedFromQueue_AndNotRecordedInHistory()
    {
        var list = PlaylistOf("A", 2);
        var outsider = Song("X");
        var player = Create(list, SequentialOnce, [outsider]);
        player.Enqueue(outsider);

        player.Next();

        Assert.Equal(["X", "A1"], player.Attempts);
        Assert.True(player.State.Queue.IsEmpty);
        Assert.Equal(["A1"], player.HistoryTitles());
    }

    [Fact]
    public void FailedHistoryTrack_PrevPassesOverIt()
    {
        var list = PlaylistOf("A", 3);
        var player = Create(list, SequentialOnce, []);
        player.Next();
        player.Next();
        player.Next();

        // A2 je u međuvremenu nestao: Prev ga preskače i ide na A1.
        player.Break(list.Tracks[1]);
        var outcome = player.Prev();

        Assert.Equal(Outcome.Started, outcome);
        Assert.Equal(["A1", "A2", "A3", "A2", "A1"], player.Attempts);
        Assert.Same(list.Tracks[0], player.State.History.Current);
        Assert.Equal(["A1", "A2", "A3"], player.HistoryTitles());
    }

    [Fact]
    public void FailedHistoryTrack_NextPassesOverIt()
    {
        var list = PlaylistOf("A", 3);
        var player = Create(list, SequentialOnce, []);
        player.Next();
        player.Next();
        player.Next();
        player.Prev();
        player.Prev();

        player.Break(list.Tracks[1]);
        player.Next();

        Assert.Equal("A3", player.Started[^1]);
        Assert.False(player.State.History.CanGoForward);
    }

    [Fact]
    public void ConsecutiveFailures_PausePlayerAtLimit()
    {
        var list = PlaylistOf("A", 10);
        var player = Create(list, ShuffleOn, list.Tracks, pauseAfter: 5);

        var outcome = player.Next();

        Assert.Equal(Outcome.PausedAfterFailures, outcome);
        Assert.Equal(5, player.Attempts.Count);
        Assert.Empty(player.Started);
    }

    [Fact]
    public void AfterPause_NextFailurePausesAgain()
    {
        var list = PlaylistOf("A", 10);
        var player = Create(list, ShuffleOn, list.Tracks, pauseAfter: 5);
        player.Next();

        var outcome = player.Next();

        Assert.Equal(Outcome.PausedAfterFailures, outcome);
        Assert.Equal(6, player.Attempts.Count);
    }

    [Fact]
    public void SuccessfulTrack_ResetsStreak()
    {
        var list = PlaylistOf("A", 9);
        var broken = list.Tracks.Where((_, index) => index != 4).ToList();
        var player = Create(list, SequentialOnce, broken, pauseAfter: 5);

        var first = player.Next();
        var second = player.Next();

        Assert.Equal(Outcome.Started, first);
        Assert.Equal(["A5"], player.Started);
        Assert.Equal(Outcome.Stopped, second);
        Assert.Equal(4, player.Streak.Count);
    }

    [Fact]
    public void DisabledRule_OnlySkips_UntilNothingIsLeft()
    {
        var list = PlaylistOf("A", 8);
        var player = Create(list, SequentialOnce, list.Tracks, pauseAfter: TrackFailureOptions.Disabled);

        var outcome = player.Next();

        Assert.Equal(Outcome.Stopped, outcome);
        Assert.Equal(8, player.Attempts.Count);
        Assert.True(player.State.History.IsEmpty);
    }
}
