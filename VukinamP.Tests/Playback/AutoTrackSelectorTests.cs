using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Selection;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class AutoTrackSelectorTests
{
    private const int Seed = 42;

    // Shuffle ide u krug samo uz Repeat; bez njega staje kad sve odsvira.
    private static readonly PlaybackModes ShuffleOn = new(Shuffle: true, Repeat: true);
    private static readonly PlaybackModes ShuffleOnce = new(Shuffle: true, Repeat: false);
    private static readonly PlaybackModes SequentialOnce = new(Shuffle: false, Repeat: false);
    private static readonly PlaybackModes SequentialRepeat = new(Shuffle: false, Repeat: true);

    private static AutoTrackSelector CreateSelector(int seed = Seed) =>
        new(DeficitPlaylistPicker.Instance, new ShuffleTrackOrderPolicy(new Random(seed)), SequentialTrackOrderPolicy.Instance);

    /// <summary>Stanje izbora koje bi kontroler čuvao u sesiji između dva izbora.</summary>
    private sealed class Session(PlaylistSet playlists, double[] weights, PlaybackModes modes)
    {
        public PlaylistSet Playlists { get; private set; } = playlists;

        public double[] Weights { get; set; } = weights;

        public PlaybackModes Modes { get; set; } = modes;

        public PlaybackCycles Cycles { get; private set; } = PlaybackCycles.Empty;

        public PlaylistCredits Credits { get; private set; } = PlaylistCredits.Empty;

        public AutoTrackRequest Request => new(Playlists, Weights, Cycles, Credits, Modes);

        public void ChangePlaylists(PlaylistSet playlists, double[] weights)
        {
            Playlists = playlists;
            Weights = weights;
            Cycles = Cycles.Reconcile(playlists);
        }

        public AutoTrackSelection Next(AutoTrackSelector selector)
        {
            var selection = selector.SelectNext(Request, TrackOrderOptions.Default);
            Cycles = selection.Cycles;
            Credits = selection.Credits;
            return selection;
        }

        public List<AutoTrackSelection> Run(AutoTrackSelector selector, int count) =>
            [.. Enumerable.Range(0, count).Select(_ => Next(selector))];

        /// <summary>Bira dok ima pesama i vraća naslove (za redni redosled bez Repeat-a).</summary>
        public List<string> RunToEnd(AutoTrackSelector selector)
        {
            var titles = new List<string>();
            while (Next(selector).Track is { } track)
            {
                titles.Add(Title(track));
            }

            return titles;
        }
    }

    private static int CountFrom(IEnumerable<AutoTrackSelection> selections, Playlist playlist) =>
        selections.Count(selection => selection.PlaylistId == playlist.Id);

    [Fact]
    public void Shuffle_PlaylistShareFollowsWeights()
    {
        var a = PlaylistOf("A", 10);
        var b = PlaylistOf("B", 10);
        var session = new Session(new PlaylistSet([a, b]), [0.75, 0.25], ShuffleOn);

        var selections = session.Run(CreateSelector(), 40);

        Assert.Equal(30, CountFrom(selections, a));
        Assert.Equal(10, CountFrom(selections, b));
    }

    [Fact]
    public void Shuffle_ShortPlaylistRestartsAlone_WeightsStayExact()
    {
        var shortList = PlaylistOf("A", 2);
        var longList = PlaylistOf("B", 30);
        var session = new Session(new PlaylistSet([shortList, longList]), [0.5, 0.5], ShuffleOn);

        var selections = session.Run(CreateSelector(), 20);

        var fromShort = selections.Where(selection => selection.PlaylistId == shortList.Id).Select(s => s.Track!.Id).ToList();
        var fromLong = selections.Where(selection => selection.PlaylistId == longList.Id).Select(s => s.Track!.Id).ToList();

        Assert.Equal(10, fromShort.Count);
        Assert.Equal(10, fromLong.Count);
        Assert.Equal(10, fromLong.Distinct().Count());

        // Kratka plejlista: svaki par uzastopnih izbora iz nje je jedan ceo ciklus.
        for (var i = 0; i < fromShort.Count; i += 2)
        {
            Assert.NotEqual(fromShort[i], fromShort[i + 1]);
        }
    }

    [Fact]
    public void Shuffle_RepeatOff_PlaysEveryTrackOnceThenStops()
    {
        var a = PlaylistOf("A", 3);
        var b = PlaylistOf("B", 4);
        var session = new Session(new PlaylistSet([a, b]), [0.5, 0.5], ShuffleOnce);
        var selector = CreateSelector();

        var titles = session.RunToEnd(selector);

        Assert.Equal(7, titles.Count);
        Assert.Equal(7, titles.Distinct().Count());
        Assert.False(session.Next(selector).HasTrack);
    }

    [Fact]
    public void Shuffle_RepeatOff_ExhaustedPlaylistIsSkipped_OthersContinue()
    {
        var shortList = PlaylistOf("S", 1);
        var longList = PlaylistOf("L", 5);
        var session = new Session(new PlaylistSet([shortList, longList]), [0.9, 0.1], ShuffleOnce);

        var selections = session.Run(CreateSelector(), 6);

        Assert.Single(selections, selection => selection.PlaylistId == shortList.Id);
        Assert.Equal(5, selections.Count(selection => selection.PlaylistId == longList.Id));
    }

    [Fact]
    public void Shuffle_RepeatOn_NeverStops()
    {
        var session = new Session(new PlaylistSet([PlaylistOf("A", 1), PlaylistOf("B", 2)]), [0.5, 0.5], ShuffleOn);

        var selections = session.Run(CreateSelector(), 100);

        Assert.All(selections, selection => Assert.True(selection.HasTrack));
    }

    [Fact]
    public void Shuffle_EmptyPlaylistIsSkipped_ItsWeightGoesToOthers()
    {
        var empty = PlaylistOf("Prazna");
        var b = PlaylistOf("B", 3);
        var session = new Session(new PlaylistSet([empty, b]), [0.5, 0.5], ShuffleOn);

        var selections = session.Run(CreateSelector(), 9);

        Assert.All(selections, selection => Assert.Equal(b.Id, selection.PlaylistId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AllPlaylistsEmpty_ReturnsNothing(bool shuffle)
    {
        var session = new Session(
            new PlaylistSet([PlaylistOf("A"), PlaylistOf("B")]), [0.5, 0.5], new PlaybackModes(shuffle, Repeat: true));

        var selection = session.Next(CreateSelector());

        Assert.False(selection.HasTrack);
        Assert.Null(selection.PlaylistId);
        Assert.Equal(PlaylistPickKind.None, selection.PickKind);
        Assert.False(selection.RestartedAll);
    }

    [Fact]
    public void NoPlaylists_ReturnsNothing()
    {
        var session = new Session(PlaylistSet.Empty, [], ShuffleOn);

        Assert.False(session.Next(CreateSelector()).HasTrack);
    }

    [Fact]
    public void Sequential_PlaysInOrder_ThenNextPlaylistByOrder_ThenStops()
    {
        var a = PlaylistOf("A", 2);
        var b = PlaylistOf("B", 2);
        var session = new Session(new PlaylistSet([a, b]), [1.0, 0.0], SequentialOnce);
        var selector = CreateSelector();

        var selections = session.Run(selector, 4);
        var end = session.Next(selector);

        Assert.Equal(["A1", "A2", "B1", "B2"], selections.Select(selection => Title(selection.Track!)));
        Assert.Equal(
            [PlaylistPickKind.Weighted, PlaylistPickKind.Weighted, PlaylistPickKind.Fallback, PlaylistPickKind.Fallback],
            selections.Select(selection => selection.PickKind));
        Assert.False(end.HasTrack);
    }

    [Fact]
    public void Sequential_InterleavesPlaylistsByWeight()
    {
        var session = new Session(new PlaylistSet([PlaylistOf("A", 3), PlaylistOf("B", 3)]), [0.5, 0.5], SequentialOnce);

        Assert.Equal(["A1", "B1", "A2", "B2", "A3", "B3"], session.RunToEnd(CreateSelector()));
    }

    [Fact]
    public void Sequential_RepeatOn_StartsOverWhenEverythingIsPlayed()
    {
        var session = new Session(new PlaylistSet([PlaylistOf("A", 2), PlaylistOf("B", 1)]), [1.0, 0.0], SequentialRepeat);

        var selections = session.Run(CreateSelector(), 6);

        Assert.Equal(["A1", "A2", "B1", "A1", "A2", "B1"], selections.Select(selection => Title(selection.Track!)));
        Assert.Equal([false, false, false, true, false, false], selections.Select(selection => selection.RestartedAll));
    }

    [Fact]
    public void Sequential_RepeatOn_RestartBeginsFromFirstTrackOfCurrentOrder()
    {
        var a = PlaylistOf("A", 3);
        var session = new Session(new PlaylistSet([a]), [1.0], SequentialRepeat);
        var selector = CreateSelector();
        session.Run(selector, 2);

        // Usred ciklusa A2 ide na kraj (A1 A3 A2): prvo se dovrši ciklus (A3), pa sve kreće od prve pesme, ne od sidra.
        session.ChangePlaylists(new PlaylistSet([a.Move(1, 2)]), [1.0]);
        var titles = session.Run(selector, 4).Select(selection => Title(selection.Track!));

        Assert.Equal(["A3", "A1", "A3", "A2"], titles);
    }

    [Fact]
    public void SharedTrack_PlayedFromOnePlaylist_IsNotPlayedAgainFromAnother()
    {
        var shared = Song("Shared");
        var a = PlaylistOf("A", shared, Song("A1"));
        var b = PlaylistOf("B", shared, Song("B1"));
        var session = new Session(new PlaylistSet([a, b]), [0.5, 0.5], SequentialOnce);

        Assert.Equal(["Shared", "B1", "A1"], session.RunToEnd(CreateSelector()));
    }

    [Fact]
    public void TogglingShuffle_DoesNotResetCycle()
    {
        var a = PlaylistOf("A", 6);
        var session = new Session(new PlaylistSet([a]), [1.0], ShuffleOn);
        var selector = CreateSelector();

        var shuffled = session.Run(selector, 3).Select(selection => selection.Track!.Id);
        session.Modes = SequentialOnce;
        var sequential = session.Run(selector, 3).Select(selection => selection.Track!.Id);
        var end = session.Next(selector);

        Assert.Equal(6, shuffled.Concat(sequential).Distinct().Count());
        Assert.False(end.HasTrack);
    }

    [Fact]
    public void AddedTrack_MidCycle_IsPlayedInSameCycle()
    {
        var a = PlaylistOf("A", 2);
        var session = new Session(new PlaylistSet([a]), [1.0], SequentialOnce);
        var selector = CreateSelector();
        session.Next(selector);

        session.ChangePlaylists(new PlaylistSet([a.Add(Song("X"))]), [1.0]);

        Assert.Equal(["A2", "X"], session.RunToEnd(selector));
    }

    [Fact]
    public void AddedPlaylist_StartsWithFreshCycle()
    {
        var a = PlaylistOf("A", 2);
        var session = new Session(new PlaylistSet([a]), [1.0], SequentialOnce);
        var selector = CreateSelector();
        session.RunToEnd(selector);

        var added = PlaylistOf("B", 2);
        session.ChangePlaylists(new PlaylistSet([a, added]), [0.0, 1.0]);

        Assert.Equal(["B1", "B2"], session.RunToEnd(selector));
    }

    [Fact]
    public void Selection_MarksTrackPlayedAndMovesAnchor_WithoutChangingInputState()
    {
        var a = PlaylistOf("A", 3);
        var request = new AutoTrackRequest(new PlaylistSet([a]), [1.0], PlaybackCycles.Empty, PlaylistCredits.Empty, SequentialOnce);

        var selection = CreateSelector().SelectNext(request, TrackOrderOptions.Default);

        var cycle = selection.Cycles.GetCycle(a.Id);
        Assert.Equal(a.Id, selection.PlaylistId);
        Assert.True(cycle.IsPlayed(selection.Track!.Id));
        Assert.Equal(selection.Track.Id, cycle.LastPicked);
        Assert.Equal<TrackId>([selection.Track.Id], selection.Cycles.Recent.Items);
        Assert.Empty(request.Cycles.Cycles);
    }

    [Fact]
    public void WeightCountMismatch_Throws()
    {
        var request = new AutoTrackRequest(
            new PlaylistSet([PlaylistOf("A", 1)]), [0.5, 0.5], PlaybackCycles.Empty, PlaylistCredits.Empty, ShuffleOn);

        Assert.Throws<ArgumentException>(() => CreateSelector().SelectNext(request, TrackOrderOptions.Default));
    }

    [Fact]
    public void PolicyClaimingAvailabilityWithoutTrack_Throws()
    {
        var broken = new AlwaysAvailableEmptyPolicy();
        var selector = new AutoTrackSelector(DeficitPlaylistPicker.Instance, broken, broken);
        var request = new AutoTrackRequest(
            new PlaylistSet([PlaylistOf("A", 1)]), [1.0], PlaybackCycles.Empty, PlaylistCredits.Empty, ShuffleOn);

        Assert.Throws<InvalidOperationException>(() => selector.SelectNext(request, TrackOrderOptions.Default));
    }

    [Fact]
    public void NullDependencies_Throw()
    {
        var policy = SequentialTrackOrderPolicy.Instance;

        Assert.Throws<ArgumentNullException>(() => new AutoTrackSelector(null!, policy, policy));
        Assert.Throws<ArgumentNullException>(() => new AutoTrackSelector(DeficitPlaylistPicker.Instance, null!, policy));
        Assert.Throws<ArgumentNullException>(() => new AutoTrackSelector(DeficitPlaylistPicker.Instance, policy, null!));
    }

    private sealed class AlwaysAvailableEmptyPolicy : ITrackOrderPolicy
    {
        public bool CanPick(Playlist playlist, PlaylistCycle cycle) => true;

        public TrackOrderPick Pick(Playlist playlist, PlaylistCycle cycle, RecentTracks recent, TrackOrderOptions options) =>
            TrackOrderPick.None;
    }
}
