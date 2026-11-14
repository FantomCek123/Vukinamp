using Microsoft.Extensions.Time.Testing;
using VuknamP.Core.Loudness;
using VuknamP.Core.Media;
using VuknamP.Core.Playlists;
using VuknamP.Core.Settings;
using VuknamP.Core.Tracks;
using VuknamP.Infrastructure.Settings;
using VuknamP.Playback.Failures;
using VuknamP.Playback.History;
using VuknamP.Playback.Normalization;
using VuknamP.Playback.Ordering;
using VuknamP.Playback.Picking;
using VuknamP.Playback.Player;
using VuknamP.Playback.Playlists;
using VuknamP.Playback.Selection;
using VuknamP.Playback.Session;
using VuknamP.Playback.Settings;
using VuknamP.Playback.TrackTransitions;
using VuknamP.Playback.Transitions;
using VuknamP.Sources.Resolving;
using VuknamP.Tests.Settings;
using static VuknamP.Tests.Playback.TestTracks;

namespace VuknamP.Tests.Playback;

/// <summary>
/// Kontroler sa lažnim engine-om i pravim pravilima izbora. Lažni engine priprema odmah, pa posle
/// <see cref="PlayerController.FlushAsync"/> su sve komande (i završene pripreme) obrađene.
/// </summary>
public sealed partial class PlayerControllerTests
{
    private const int TrackFailureOptionsDefault = TrackFailureOptions.DefaultConsecutiveFailures;

    private static readonly TimeSpan NearEnd = TimeSpan.FromMinutes(3) - TimeSpan.FromSeconds(10);

    [Fact]
    public async Task New_IsStoppedWithoutTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));

        var snapshot = fixture.Controller.Snapshot;

        Assert.Equal(PlayerStatus.Stopped, snapshot.Status);
        Assert.Null(snapshot.Track);
        Assert.False(snapshot.CanSeek);
        Assert.Equal(1f, snapshot.Volume);
        Assert.Single(snapshot.Playlists.Playlists);
        Assert.Equal([1.0], snapshot.Transition.Weights);
    }

    // Slika videa se usklađuje sa zvukom koji se čuje, pa snimak nosi kašnjenje izlaza engine-a.
    [Fact]
    public async Task Snapshot_CarriesEngineOutputLatency()
    {
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);

        Assert.Equal(FakePlaybackEngine.DefaultOutputLatency, fixture.Controller.Snapshot.OutputLatency);

        fixture.Controller.PlayTrack(playlist.Tracks[0], playlist.Id);
        await fixture.SettleAsync();

        Assert.Equal(FakePlaybackEngine.DefaultOutputLatency, fixture.Controller.Snapshot.OutputLatency);
    }

    [Fact]
    public async Task PlayTrack_StartsTrackAndRecordsHistory()
    {
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);

        fixture.Controller.PlayTrack(playlist.Tracks[1], playlist.Id);
        await fixture.SettleAsync();

        var snapshot = fixture.Controller.Snapshot;
        Assert.Equal(PlayerStatus.Playing, snapshot.Status);
        Assert.Equal("p2", Title(snapshot.Track!));
        Assert.True(snapshot.CanSeek);
        Assert.Equal("p2", fixture.PlayingTitle);
        Assert.Equal(["p2"], fixture.HistoryTitles);
        Assert.True(snapshot.Transition.IsRunning);
    }

    [Fact]
    public async Task Play_WithNothingPlayedYet_StartsFirstTrackOfPlaylist()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));

        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);
    }

    [Fact]
    public async Task TrackEnded_PlaysNextTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();

        await fixture.EndCurrentAsync();

        Assert.Equal("p2", fixture.PlayingTitle);
        Assert.Equal(["p1", "p2"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task TrackEnded_StaleTrack_IsIgnored()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        var first = fixture.Engine.Current!;
        fixture.Controller.Next();
        await fixture.SettleAsync();

        fixture.Engine.EndTrack(first);
        await fixture.SettleAsync();

        Assert.Equal("p2", fixture.PlayingTitle);
        Assert.Equal(2, fixture.Engine.Played.Count);
    }

    [Fact]
    public async Task Tick_FarFromEnd_DoesNotPreload()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();

        await fixture.TickAsync();

        Assert.Single(fixture.Engine.Prepared);
    }

    [Fact]
    public async Task Tick_NearEnd_PreloadsNextWithoutCommittingIt()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();

        fixture.Engine.Current!.Position = NearEnd;
        await fixture.TickAsync();

        Assert.Equal(2, fixture.Engine.Prepared.Count);
        Assert.Equal("p2", TitleOf(fixture.Engine.Prepared[1]));
        Assert.Single(fixture.Engine.Played);
        Assert.Equal(["p1"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task Tick_ResolverNeedsLeadTime_PreloadsEarlier()
    {
        // 70 s pre kraja: uobičajena priprema (15 s + crossfade) još ne kreće, a sa 60 s za skidanje kreće.
        var position = TimeSpan.FromMinutes(3) - TimeSpan.FromSeconds(70);
        await using var plain = new Fixture(PlaylistOf("p", 3));
        await plain.PlayAsync();
        plain.Engine.Current!.Position = position;
        await plain.TickAsync();

        await using var slow = new Fixture(PlaylistOf("p", 3), resolver: new LeadTimeResolver(TimeSpan.FromSeconds(60)));
        await slow.PlayAsync();
        slow.Engine.Current!.Position = position;
        await slow.TickAsync();

        Assert.Single(plain.Engine.Prepared);
        Assert.Equal(2, slow.Engine.Prepared.Count);
    }

    [Fact]
    public async Task PlayTrack_OutsidePlaylists_WhenNothingPlays_Plays()
    {
        await using var fixture = new Fixture(PlaylistOf("p"), resolver: new AnyLocationResolver());

        fixture.Controller.PlayTrack(YouTubeSong);
        await fixture.WaitUntilAsync(() => fixture.Engine.Current is not null);

        Assert.Equal(YouTubeFileName, fixture.PlayingTitle);
        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);
    }

    [Fact]
    public async Task PlayNext_OutsidePlaylists_PlaysAfterCurrentTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3), resolver: new AnyLocationResolver());
        await fixture.PlayAsync();

        fixture.Controller.PlayNext(YouTubeSong);
        await fixture.SettleAsync();
        await fixture.EndCurrentAsync();
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle != "p1");

        Assert.Equal(YouTubeFileName, fixture.PlayingTitle);
    }

    [Fact]
    public async Task AfterQueuedTrackOutsidePlaylists_PlaylistContinues()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3), resolver: new AnyLocationResolver());
        await fixture.PlayAsync();
        fixture.Controller.PlayNext(YouTubeSong);
        await fixture.SettleAsync();

        await fixture.EndCurrentAsync();
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle == YouTubeFileName);
        await fixture.EndCurrentAsync();
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle != YouTubeFileName || fixture.Controller.Snapshot.Status == PlayerStatus.Stopped);

        Assert.Equal("p2", fixture.PlayingTitle);
    }

    [Fact]
    public async Task AfterQueuedTrackOutsidePlaylists_WithPreloads_PlaylistContinues()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3), resolver: new AnyLocationResolver());
        await fixture.PlayAsync();
        fixture.Controller.PlayNext(YouTubeSong);
        await fixture.SettleAsync();
        await fixture.PreloadAsync();
        await fixture.EndCurrentAsync();
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle == YouTubeFileName);

        await fixture.PreloadAsync();
        await fixture.EndCurrentAsync();
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle != YouTubeFileName || fixture.Controller.Snapshot.Status == PlayerStatus.Stopped);

        Assert.Equal("p2", fixture.PlayingTitle);
    }

    [Fact]
    public async Task AfterTrackOutsidePlaylistsPlayedFromStop_PlaylistStarts()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3), resolver: new AnyLocationResolver());

        fixture.Controller.PlayTrack(YouTubeSong);
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle == YouTubeFileName);
        await fixture.PreloadAsync();
        await fixture.EndCurrentAsync();
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle != YouTubeFileName || fixture.Controller.Snapshot.Status == PlayerStatus.Stopped);

        Assert.Equal("p1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task AfterTrackOutsidePlaylists_WhenPlaylistWasPlayedThrough_Stops()
    {
        // Bez Repeat-a plejer staje kad su sve pesme plejliste već odsvirane u ovom prolazu (pravilo iz odeljka 2).
        await using var fixture = new Fixture(PlaylistOf("p", 2), resolver: new AnyLocationResolver());
        await fixture.PlayAsync();
        await fixture.EndCurrentAsync();
        fixture.Controller.PlayNext(YouTubeSong);
        await fixture.SettleAsync();
        await fixture.EndCurrentAsync();
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle == YouTubeFileName);

        await fixture.EndCurrentAsync();

        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);
    }

    [Fact]
    public async Task PlayNext_OutsidePlaylists_AfterPreload_PlaysAfterCurrentTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3), resolver: new AnyLocationResolver());
        await fixture.PlayAsync();
        await fixture.PreloadAsync();

        fixture.Controller.PlayNext(YouTubeSong);
        await fixture.SettleAsync();
        await fixture.TickAsync();
        await fixture.EndCurrentAsync();
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle != "p1");

        Assert.Equal(YouTubeFileName, fixture.PlayingTitle);
    }

    [Fact]
    public async Task TrackEnded_PlaysPreloadedTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        var preloaded = fixture.Engine.Prepared[1];

        await fixture.EndCurrentAsync();

        // Zakazana pesma je krenula sama u engine-u (gapless prelaz), bez nove komande Play.
        Assert.Same(preloaded, fixture.Engine.Current);
        Assert.Same(preloaded, Assert.Single(fixture.Engine.Started));
        Assert.Single(fixture.Engine.Played);
        Assert.Equal(2, fixture.Engine.Prepared.Count);
        Assert.Equal(["p1", "p2"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task Preload_IsScheduledInEngineWithoutCommittingIt()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();

        await fixture.PreloadAsync();

        Assert.Same(fixture.Engine.Prepared[1], fixture.Engine.Scheduled);
        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(["p1"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task TrackStarted_ScheduledTrackBecomesCurrent()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();

        // Početak crossfade-a: prethodna pesma se još čuje, ali sledeća je već trenutna.
        fixture.Engine.StartScheduled();
        await fixture.SettleAsync();

        var snapshot = fixture.Controller.Snapshot;
        Assert.Equal(PlayerStatus.Playing, snapshot.Status);
        Assert.Equal("p2", Title(snapshot.Track!));
        Assert.Equal(["p1", "p2"], fixture.HistoryTitles);
        Assert.True(snapshot.Transition.IsRunning);
        Assert.Single(fixture.Engine.Played);
    }

    [Fact]
    public async Task TrackStarted_ThenTrackEnded_ContinuesFromAdoptedTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        var first = fixture.Engine.Current!;
        fixture.Engine.StartScheduled();
        await fixture.SettleAsync();

        // Kraj prethodne pesme posle crossfade-a ne zanima kontroler.
        fixture.Engine.EndTrack(first);
        await fixture.SettleAsync();
        await fixture.EndCurrentAsync();

        Assert.Equal("p3", fixture.PlayingTitle);
        Assert.Equal(["p1", "p2", "p3"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task TrackStarted_WhilePausing_StaysPaused()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        fixture.Controller.Pause();
        await fixture.SettleAsync();

        // Prelaz je počeo dok se pesma još utišavala za pauzu.
        fixture.Engine.StartScheduled();
        await fixture.SettleAsync();

        var snapshot = fixture.Controller.Snapshot;
        Assert.Equal(PlayerStatus.Paused, snapshot.Status);
        Assert.Equal("p2", Title(snapshot.Track!));
        Assert.False(snapshot.Transition.IsRunning);
    }

    [Fact]
    public async Task TrackStarted_ForDiscardedTrack_IsIgnored()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        var discarded = fixture.Engine.Prepared[1];
        fixture.Controller.SetShuffle(true);
        await fixture.SettleAsync();

        fixture.Engine.RaiseTrackStarted(discarded);
        await fixture.SettleAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(["p1"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task ChangeAfterTransitionStarted_AdoptsTrackAndKeepsChange()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        var scheduled = fixture.Engine.Prepared[1];

        // Engine je pokrenuo prelaz, ali poruka o tome stiže tek posle komande.
        fixture.Engine.StartScheduled(raiseEvent: false);
        fixture.Controller.Enqueue(Song("queued"));
        await fixture.SettleAsync();

        Assert.False(scheduled.IsDisposed);
        Assert.Equal("p2", Title(fixture.Controller.Snapshot.Track!));
        Assert.Equal(["p1", "p2"], fixture.HistoryTitles);
        Assert.Equal(["queued"], QueueTitles(fixture));

        fixture.Engine.RaiseTrackStarted(scheduled);
        await fixture.SettleAsync();
        await fixture.EndCurrentAsync();

        Assert.Equal("queued", fixture.PlayingTitle);
        Assert.Equal(["p1", "p2", "queued"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task Previous_AfterTransitionStarted_GoesBackFromAdoptedTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 4));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        fixture.Engine.StartScheduled(raiseEvent: false);

        fixture.Controller.Previous();
        await fixture.SettleAsync();

        // Prelaz na p2 je već počeo, pa je p2 u istoriji, a Prev vodi na p1.
        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(["p1", "p2"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task Stop_UnschedulesAndClosesPreload()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();

        fixture.Controller.Stop();
        await fixture.SettleAsync();

        Assert.Null(fixture.Engine.Scheduled);
        Assert.True(fixture.Engine.Prepared[1].IsDisposed);
        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);
    }

    [Fact]
    public async Task CrossfadeSettings_ReachEngineAndApplyAtOnce()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        Assert.Equal(TrackTransitionOptions.DefaultCrossfadeDuration, fixture.Engine.CrossfadeDuration);

        fixture.Settings.Set(CrossfadeDurationSetting.Instance, TimeSpan.FromSeconds(8));
        await fixture.SettleAsync();
        Assert.Equal(TimeSpan.FromSeconds(8), fixture.Engine.CrossfadeDuration);

        fixture.Settings.Set(TrackTransitionModeSetting.Instance, TrackTransitionMode.Gapless);
        await fixture.SettleAsync();
        Assert.Equal(TimeSpan.Zero, fixture.Engine.CrossfadeDuration);
    }

    [Fact]
    public async Task Tick_PreloadsBeforeCrossfadeStarts()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        var crossfade = TrackTransitionOptions.DefaultCrossfadeDuration;
        var current = fixture.Engine.Current!;

        current.Position = current.Duration - PlayerController.PreloadLeadTime - crossfade - TimeSpan.FromSeconds(1);
        await fixture.TickAsync();
        Assert.Single(fixture.Engine.Prepared);

        current.Position += TimeSpan.FromSeconds(2);
        await fixture.TickAsync();
        Assert.Equal(2, fixture.Engine.Prepared.Count);
    }

    [Fact]
    public async Task Tick_WithGapless_PreloadsOnlyBeforeEnd()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        fixture.Settings.Set(TrackTransitionModeSetting.Instance, TrackTransitionMode.Gapless);
        await fixture.PlayAsync();
        var current = fixture.Engine.Current!;

        current.Position = current.Duration - PlayerController.PreloadLeadTime - TimeSpan.FromSeconds(1);
        await fixture.TickAsync();

        Assert.Single(fixture.Engine.Prepared);
    }

    [Fact]
    public async Task Next_UsesValidPreload()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();

        fixture.Controller.Next();
        await fixture.SettleAsync();

        Assert.Same(fixture.Engine.Prepared[1], fixture.Engine.Played[^1]);
        Assert.Equal(2, fixture.Engine.Prepared.Count);
    }

    [Fact]
    public async Task Queue_WhenEmptied_ContinuesPlannedOrder_AndSkipsQueuedTracks()
    {
        var playlist = PlaylistOf("p", 6);
        await using var fixture = new Fixture(playlist);
        await fixture.PlayAsync();

        fixture.Controller.Enqueue(playlist.Tracks[3]);
        fixture.Controller.Enqueue(playlist.Tracks[4]);
        await fixture.SettleAsync();

        Assert.Equal(["p1", "p4", "p5", "p2", "p3", "p6"], await fixture.PlayThroughAsync(6));
        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);
    }

    [Fact]
    public async Task Queue_WithShuffle_QueuedTrackIsNotRepeatedInCycle()
    {
        var playlist = PlaylistOf("p", 6);
        await using var fixture = new Fixture(playlist);
        fixture.Controller.SetShuffle(true);
        await fixture.PlayAsync();

        var queued = playlist.Tracks.First(track => Title(track) != fixture.PlayingTitle);
        fixture.Controller.Enqueue(queued);
        await fixture.SettleAsync();

        var played = await fixture.PlayThroughAsync(6);

        Assert.Equal(Title(queued), played[1]);
        Assert.Equal(6, played.Distinct().Count());
    }

    [Fact]
    public async Task Queue_WithShuffle_AfterQueue_PlaysTrackPreloadedBeforeEnqueue()
    {
        var playlist = PlaylistOf("p", 8);
        await using var fixture = new Fixture(playlist);
        fixture.Controller.SetShuffle(true);
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        var planned = TitleOf(fixture.Engine.Prepared[^1]);
        var queued = playlist.Tracks.First(track => Title(track) != fixture.PlayingTitle && Title(track) != planned);

        fixture.Controller.Enqueue(queued);
        await fixture.SettleAsync();
        await fixture.EndCurrentAsync();

        Assert.Equal(Title(queued), fixture.PlayingTitle);

        await fixture.EndCurrentAsync();

        Assert.Equal(planned, fixture.PlayingTitle);
    }

    [Fact]
    public async Task Queue_WithShuffle_AfterQueue_PlaysTrackThatWouldHaveComeNext()
    {
        // Isti seed: bez queue-a druga pesma je X; sa queue-om dodatim odmah, posle queue-a dolazi isto X.
        var playlist = PlaylistOf("p", 8);
        await using var reference = new Fixture(playlist);
        reference.Controller.SetShuffle(true);
        await reference.PlayAsync();
        await reference.EndCurrentAsync();
        var expected = reference.PlayingTitle;

        await using var fixture = new Fixture(playlist);
        fixture.Controller.SetShuffle(true);
        await fixture.PlayAsync();
        var queued = playlist.Tracks.First(track => Title(track) != fixture.PlayingTitle && Title(track) != expected);
        fixture.Controller.Enqueue(queued);
        await fixture.SettleAsync();

        Assert.Equal([Title(queued), expected], (await fixture.PlayThroughAsync(3)).Skip(1).Take(2));
    }

    [Fact]
    public async Task Queue_PlannedTrackPlayedManually_IsNotPlayedAgainAfterQueue()
    {
        var playlist = PlaylistOf("p", 4);
        await using var fixture = new Fixture(playlist);
        await fixture.PlayAsync();

        fixture.Controller.Enqueue(playlist.Tracks[3]);
        fixture.Controller.PlayTrack(playlist.Tracks[1], playlist.Id);
        await fixture.SettleAsync();

        Assert.Equal(["p2", "p4", "p3"], await fixture.PlayThroughAsync(3));
    }

    [Fact]
    public async Task Enqueue_DiscardsPreloadAndQueuedTrackPlaysNext()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();

        fixture.Controller.Enqueue(Song("queued"));
        await fixture.SettleAsync();

        Assert.True(fixture.Engine.Prepared[1].IsDisposed);
        Assert.Single(fixture.Controller.Snapshot.Queue.Tracks);

        await fixture.EndCurrentAsync();

        Assert.Equal("queued", fixture.PlayingTitle);
        Assert.Empty(fixture.Controller.Snapshot.Queue.Tracks);
    }

    [Fact]
    public async Task SetShuffle_DiscardsPreload()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();

        fixture.Controller.SetShuffle(true);
        await fixture.SettleAsync();

        Assert.True(fixture.Engine.Prepared[1].IsDisposed);
        Assert.True(fixture.Controller.Snapshot.Modes.Shuffle);
    }

    [Fact]
    public async Task Next_TwiceWhileLoading_SkipsOneTrackAndKeepsItOutOfHistory()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 4));
        await fixture.PlayAsync();
        fixture.Engine.Gates[PathOf("p2")] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        fixture.Controller.Next();
        await fixture.SettleAsync();
        Assert.Equal("p1", fixture.PlayingTitle);

        fixture.Controller.Next();
        await fixture.SettleAsync();

        Assert.Equal("p3", fixture.PlayingTitle);
        Assert.Equal(["p1", "p3"], fixture.HistoryTitles);

        await fixture.EndCurrentAsync();
        Assert.Equal("p4", fixture.PlayingTitle);
    }

    [Fact]
    public async Task Status_WhileFirstTrackLoads_IsLoading()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 2));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Engine.Gates[PathOf("p1")] = gate;

        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal(PlayerStatus.Loading, fixture.Controller.Snapshot.Status);
        Assert.Equal("p1", Title(fixture.Controller.Snapshot.Track!));

        gate.SetResult();
        await fixture.WaitUntilAsync(() => fixture.Controller.Snapshot.Status == PlayerStatus.Playing);
    }

    [Fact]
    public async Task Previous_PlaysPreviousTrackFromHistory()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.EndCurrentAsync();

        fixture.Controller.Previous();
        await fixture.SettleAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(3, fixture.Engine.Played.Count);
    }

    [Fact]
    public async Task Previous_WithoutHistory_RestartsCurrentTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Engine.Current!.Position = TimeSpan.FromSeconds(30);

        fixture.Controller.Previous();
        await fixture.SettleAsync();

        Assert.Equal([TimeSpan.Zero], fixture.Engine.Seeks);
        Assert.Single(fixture.Engine.Played);
    }

    [Fact]
    public async Task MissingTrack_IsSkippedSilently()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        fixture.Engine.FailingPaths.Add(PathOf("p2"));
        var pauses = 0;
        fixture.Controller.PausedAfterFailures += (_, _) => pauses++;
        await fixture.PlayAsync();

        await fixture.EndCurrentAsync();

        Assert.Equal("p3", fixture.PlayingTitle);
        Assert.Equal(["p1", "p3"], fixture.HistoryTitles);
        Assert.Equal(0, pauses);
    }

    [Fact]
    public async Task DecoderErrorBeforeAnyAudio_IsTreatedAsFailure()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        fixture.Engine.BrokenPaths.Add(PathOf("p2"));
        await fixture.PlayAsync();

        fixture.Controller.Next();
        await fixture.SettleAsync();

        Assert.Equal("p3", fixture.PlayingTitle);
        Assert.True(fixture.Engine.Prepared.Single(track => TitleOf(track) == "p2").IsDisposed);
    }

    [Fact]
    public async Task FailuresInARow_PauseAndRaiseEvent_AndNextFailurePausesAgain()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 7));
        foreach (var index in Enumerable.Range(2, 6))
        {
            fixture.Engine.FailingPaths.Add(PathOf($"p{index}"));
        }

        var counts = new List<int>();
        fixture.Controller.PausedAfterFailures += (_, e) => counts.Add(e.FailureCount);
        await fixture.PlayAsync();

        await fixture.EndCurrentAsync();

        Assert.Equal([TrackFailureOptionsDefault], counts);
        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);

        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal([TrackFailureOptionsDefault, TrackFailureOptionsDefault + 1], counts);
    }

    [Fact]
    public async Task FailureRuleDisabled_AllTracksBroken_StopsInsteadOfSkippingForever()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        fixture.Settings.Set(PauseAfterFailuresSetting.Instance, 0);
        fixture.Controller.SetShuffle(true);
        foreach (var index in Enumerable.Range(1, 3))
        {
            fixture.Engine.FailingPaths.Add(PathOf($"p{index}"));
        }

        var counts = new List<int>();
        fixture.Controller.PausedAfterFailures += (_, e) => counts.Add(e.FailureCount);

        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal([3], counts);
        Assert.Empty(fixture.Engine.Played);
    }

    [Fact]
    public async Task FailureGoingBack_ContinuesBackward()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.EndCurrentAsync();
        await fixture.EndCurrentAsync();
        fixture.Engine.FailingPaths.Add(PathOf("p2"));

        fixture.Controller.Previous();
        await fixture.SettleAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task PauseAndPlay_ControlEngineAndTransitionClock()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Time.Advance(TimeSpan.FromSeconds(10));

        fixture.Controller.Pause();
        await fixture.SettleAsync();
        fixture.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(1, fixture.Engine.PauseCount);
        Assert.Equal(PlayerStatus.Paused, fixture.Controller.Snapshot.Status);
        Assert.Equal(TimeSpan.FromSeconds(10), fixture.Controller.Snapshot.Transition.Elapsed);
        Assert.False(fixture.Controller.Snapshot.Transition.IsRunning);

        fixture.Controller.Play();
        await fixture.SettleAsync();
        fixture.Time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(1, fixture.Engine.ResumeCount);
        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);
        Assert.Equal(TimeSpan.FromSeconds(15), fixture.Controller.Snapshot.Transition.Elapsed);
    }

    [Fact]
    public async Task PlayPause_Toggles()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));

        fixture.Controller.PlayPause();
        await fixture.SettleAsync();
        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);

        fixture.Controller.PlayPause();
        await fixture.SettleAsync();
        Assert.Equal(PlayerStatus.Paused, fixture.Controller.Snapshot.Status);
    }

    [Fact]
    public async Task Stop_StopsEngineAndPlayRestartsSameTrackFromStart()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Engine.Current!.Position = TimeSpan.FromSeconds(30);

        fixture.Controller.Stop();
        await fixture.SettleAsync();

        var stopped = fixture.Controller.Snapshot;
        Assert.Equal(1, fixture.Engine.StopCount);
        Assert.Equal(PlayerStatus.Stopped, stopped.Status);
        Assert.Equal("p1", Title(stopped.Track!));
        Assert.Equal(TimeSpan.Zero, stopped.Position);

        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(TimeSpan.Zero, fixture.Engine.Prepared[^1].StartPosition);
        Assert.Equal(["p1"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task Seek_WhilePlaying_SeeksEngine()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();

        fixture.Controller.Seek(TimeSpan.FromSeconds(40));
        await fixture.SettleAsync();

        Assert.Equal([TimeSpan.FromSeconds(40)], fixture.Engine.Seeks);
        Assert.Equal(TimeSpan.FromSeconds(40), fixture.Controller.Snapshot.Position);
    }

    [Fact]
    public async Task Seek_WhileStopped_IsWhereNextPlayStarts()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Controller.Stop();

        fixture.Controller.Seek(TimeSpan.FromSeconds(40));
        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal(TimeSpan.FromSeconds(40), fixture.Engine.Prepared[^1].StartPosition);
    }

    [Fact]
    public async Task SeekBy_StaysInsideTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Engine.Current!.Position = TimeSpan.FromSeconds(10);

        fixture.Controller.SeekBy(TimeSpan.FromSeconds(-30));
        await fixture.SettleAsync();
        fixture.Controller.SeekBy(TimeSpan.FromMinutes(10));
        await fixture.SettleAsync();

        Assert.Equal([TimeSpan.Zero, fixture.Engine.TrackDuration], fixture.Engine.Seeks);
    }

    [Fact]
    public async Task VolumeAndBalance_ReachEngineAndSnapshot()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));

        fixture.Controller.SetVolume(0.5f);
        fixture.Controller.SetBalance(-0.25f);
        await fixture.SettleAsync();

        Assert.Equal(0.5f, fixture.Engine.Volume);
        Assert.Equal(-0.25f, fixture.Engine.Balance);
        Assert.Equal(0.5f, fixture.Controller.Snapshot.Volume);
        Assert.Equal(-0.25f, fixture.Controller.Snapshot.Balance);
    }

    [Fact]
    public async Task InvalidArguments_ThrowOnCallerThread()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));

        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Controller.SetVolume(1.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Controller.SetBalance(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Controller.Seek(TimeSpan.FromSeconds(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Controller.SetTransitionTime(TimeSpan.FromSeconds(-1)));
        Assert.Throws<ArgumentNullException>(() => fixture.Controller.PlayTrack(null!));
    }

    [Fact]
    public async Task EndOfList_WithoutRepeat_Stops()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 2));
        await fixture.PlayAsync();
        await fixture.EndCurrentAsync();

        await fixture.EndCurrentAsync();

        var snapshot = fixture.Controller.Snapshot;
        Assert.Equal(PlayerStatus.Stopped, snapshot.Status);
        Assert.False(snapshot.Transition.IsRunning);
        Assert.Equal(2, fixture.Engine.Played.Count);
    }

    [Fact]
    public async Task EndOfList_WithRepeat_StartsOver()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 2));
        fixture.Controller.SetRepeat(true);
        await fixture.PlayAsync();
        await fixture.EndCurrentAsync();

        await fixture.EndCurrentAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.True(fixture.Controller.Snapshot.Modes.Repeat);
    }

    [Fact]
    public async Task Next_AtEndOfList_KeepsCurrentPlaying()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 1));
        await fixture.PlayAsync();

        fixture.Controller.Next();
        await fixture.SettleAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);
    }

    [Fact]
    public async Task TransitionControls_ChangeClock()
    {
        var first = PlaylistOf("a", 2);
        var second = PlaylistOf("b", 2);
        await using var fixture = new Fixture(new PlaylistSet([first, second]));

        fixture.Controller.SetTransitionTime(TimeSpan.FromMinutes(15));
        await fixture.SettleAsync();
        var middle = fixture.Controller.Snapshot.Transition;
        Assert.Equal(TimeSpan.FromMinutes(15), middle.Elapsed);
        Assert.Equal(TransitionSchedule.DefaultDuration, middle.Duration);
        Assert.Equal(2, middle.Weights.Count);

        fixture.Controller.PauseTransition();
        await fixture.SettleAsync();
        Assert.True(fixture.Controller.Snapshot.Transition.IsPaused);

        fixture.Controller.ResumeTransition();
        fixture.Controller.SkipToNextPlaylist();
        await fixture.SettleAsync();
        Assert.False(fixture.Controller.Snapshot.Transition.IsPaused);
        Assert.Equal(TransitionSchedule.DefaultDuration, fixture.Controller.Snapshot.Transition.Elapsed);
        Assert.Equal([0.0, 1.0], fixture.Controller.Snapshot.Transition.Weights);

        fixture.Controller.ResetTransition();
        await fixture.SettleAsync();
        Assert.Equal(TimeSpan.Zero, fixture.Controller.Snapshot.Transition.Elapsed);
    }

    [Fact]
    public async Task TransitionTime_ChangesWhichPlaylistIsPicked()
    {
        var first = PlaylistOf("a", 3);
        var second = PlaylistOf("b", 3);
        await using var fixture = new Fixture(new PlaylistSet([first, second]));

        fixture.Controller.SetTransitionTime(TransitionSchedule.DefaultDuration);
        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal("b1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task TransitionEnded_NextTrackComesFromOpenPlaylist()
    {
        var first = PlaylistOf("a", 3);
        var second = PlaylistOf("b", 3);
        await using var fixture = new Fixture(new PlaylistSet([first, second]));

        // Tranzicija je gotova (bez otvorene plejliste bila bi poslednja, "b"); otvorena je prva.
        fixture.Controller.SetTransitionTime(TransitionSchedule.DefaultDuration + TimeSpan.FromMinutes(10));
        fixture.Controller.SetOpenPlaylist(first.Id);
        fixture.Controller.Play();
        await fixture.SettleAsync();
        Assert.Equal("a1", fixture.PlayingTitle);
        Assert.Equal([1.0, 0.0], fixture.Controller.Snapshot.Transition.Weights);

        fixture.Controller.Next();
        await fixture.SettleAsync();
        Assert.Equal("a2", fixture.PlayingTitle);

        // Druga kartica: sledeća pesma iz nje.
        fixture.Controller.SetOpenPlaylist(second.Id);
        fixture.Controller.Next();
        await fixture.SettleAsync();
        Assert.Equal("b1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task TransitionTurnedOff_NextComesFromOpenPlaylist_TurnedOnContinues()
    {
        var first = PlaylistOf("a", 3);
        var second = PlaylistOf("b", 3);
        await using var fixture = new Fixture(new PlaylistSet([first, second]));

        // Na početku tranzicije bira se prva; isključena tranzicija prepušta izbor otvorenoj (drugoj).
        fixture.Controller.SetOpenPlaylist(second.Id);
        fixture.Controller.SetTransitionEnabled(false);
        fixture.Controller.Play();
        await fixture.SettleAsync();
        Assert.Equal("b1", fixture.PlayingTitle);
        Assert.False(fixture.Controller.Snapshot.Transition.IsEnabled);
        Assert.False(fixture.Controller.Snapshot.Transition.IsActive);
        Assert.False(fixture.Controller.Snapshot.Transition.IsRunning);
        Assert.False(fixture.Controller.GetSessionState().Transition.IsEnabled);

        fixture.Controller.SetTransitionEnabled(true);
        fixture.Controller.Next();
        await fixture.SettleAsync();
        Assert.True(fixture.Controller.Snapshot.Transition.IsActive);
        Assert.Equal("a1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task TransitionTurnedOnAfterTheEnd_StartsOver()
    {
        var first = PlaylistOf("a", 3);
        var second = PlaylistOf("b", 3);
        await using var fixture = new Fixture(new PlaylistSet([first, second]));
        fixture.Controller.SetTransitionTime(TransitionSchedule.DefaultDuration + TimeSpan.FromMinutes(5));
        await fixture.SettleAsync();
        Assert.False(fixture.Controller.Snapshot.Transition.IsActive);

        fixture.Controller.SetTransitionEnabled(true);
        await fixture.SettleAsync();

        Assert.True(fixture.Controller.Snapshot.Transition.IsActive);
        Assert.True(fixture.Controller.Snapshot.Transition.Elapsed < TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task TransitionEnded_OpenPlaylistEmpty_UsesTheCurve()
    {
        var first = new Playlist(PlaylistId.New(), "prazna", []);
        var second = PlaylistOf("b", 3);
        await using var fixture = new Fixture(new PlaylistSet([first, second]));

        fixture.Controller.SetTransitionTime(TransitionSchedule.DefaultDuration);
        fixture.Controller.SetOpenPlaylist(first.Id);
        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal("b1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task QueueCommands_ChangeQueue()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        var a = Song("a");
        var b = Song("b");
        var c = Song("c");

        fixture.Controller.Enqueue(a);
        fixture.Controller.Enqueue(b);
        fixture.Controller.PlayNext(c);
        await fixture.SettleAsync();
        Assert.Equal(["c", "a", "b"], QueueTitles(fixture));

        fixture.Controller.MoveInQueue(0, 2);
        await fixture.SettleAsync();
        Assert.Equal(["a", "b", "c"], QueueTitles(fixture));

        fixture.Controller.RemoveFromQueue(b.Id);
        await fixture.SettleAsync();
        Assert.Equal(["a", "c"], QueueTitles(fixture));

        fixture.Controller.ClearQueue();
        await fixture.SettleAsync();
        Assert.Empty(QueueTitles(fixture));
    }

    [Fact]
    public async Task QueueCommand_WithBadIndex_IsIgnoredAndPlayerKeepsWorking()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));

        fixture.Controller.MoveInQueue(3, 5);
        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task SetPlaylists_KeepsSessionFilesOfRemainingPlaylists()
    {
        var first = PlaylistOf("a", 2);
        var second = PlaylistOf("b", 2);
        var session = PlaybackSessionState.Initial with
        {
            Playlists = [new SessionPlaylist(first.Id, @"C:\Lists\a.m3u"), new SessionPlaylist(second.Id, @"C:\Lists\b.m3u")],
        };
        await using var fixture = new Fixture(new PlaylistSet([first, second]), session);

        fixture.Controller.SetPlaylists(new PlaylistSet([first]));
        await fixture.SettleAsync();

        Assert.Equal([first.Id], fixture.Controller.GetSessionState().Playlists.Select(file => file.Id));
        Assert.Single(fixture.Controller.Snapshot.Playlists.Playlists);
    }

    [Fact]
    public async Task SetPlaylists_WithDuplicateFiles_ThrowsOnCallerThread()
    {
        var playlist = PlaylistOf("a", 2);
        await using var fixture = new Fixture(playlist);
        var file = new SessionPlaylist(playlist.Id, @"C:\Lists\a.m3u");

        Assert.Throws<ArgumentException>(() => fixture.Controller.SetPlaylists(new PlaylistSet([playlist]), [file, file]));
    }

    [Fact]
    public async Task Startup_RestoresSessionAndPlayResumesAtPosition()
    {
        var playlist = PlaylistOf("p", 3);
        var last = playlist.Tracks[1];
        var session = PlaybackSessionState.Initial with
        {
            Selection = TrackSelectionState.Empty with { History = PlaybackHistory.Empty.Record(last) },
            ResumePosition = TimeSpan.FromSeconds(42),
            Modes = new PlaybackModes(Shuffle: true, Repeat: false),
            Transition = new TransitionClockState { Elapsed = TimeSpan.FromMinutes(10) },
        };
        await using var fixture = new Fixture(playlist, session);

        var snapshot = fixture.Controller.Snapshot;
        Assert.Equal(PlayerStatus.Stopped, snapshot.Status);
        Assert.Equal("p2", Title(snapshot.Track!));
        Assert.Equal(TimeSpan.FromSeconds(42), snapshot.Position);
        Assert.True(snapshot.Modes.Shuffle);
        Assert.Equal(TimeSpan.FromMinutes(10), snapshot.Transition.Elapsed);

        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal("p2", fixture.PlayingTitle);
        Assert.Equal(TimeSpan.FromSeconds(42), fixture.Engine.Prepared[^1].StartPosition);
        Assert.Equal(["p2"], fixture.HistoryTitles);
    }

    [Fact]
    public async Task GetSessionState_HasLivePositionAndClock()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Engine.Current!.Position = TimeSpan.FromSeconds(30);
        fixture.Time.Advance(TimeSpan.FromSeconds(12));

        var state = fixture.Controller.GetSessionState();

        Assert.Equal(TimeSpan.FromSeconds(30), state.ResumePosition);
        Assert.Equal(TimeSpan.FromSeconds(12), state.Transition.Elapsed);
        Assert.Equal("p1", Title(state.Selection.History.Current!));
    }

    [Fact]
    public async Task GetSessionSnapshot_HasPlaylistsAndStateFromSameMoment()
    {
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);
        fixture.Controller.AddTracks(playlist.Id, Songs("n", 2));
        await fixture.SettleAsync();

        var snapshot = fixture.Controller.GetSessionSnapshot();

        Assert.Same(fixture.Controller.Snapshot.Playlists, snapshot.Playlists);
        Assert.Equal(5, snapshot.Playlists[0].Count);
        Assert.Equal(fixture.Controller.GetSessionState(), snapshot.State);
    }

    [Fact]
    public async Task GetSessionSnapshot_Unchanged_IsEqual()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));

        Assert.Equal(fixture.Controller.GetSessionSnapshot(), fixture.Controller.GetSessionSnapshot());
    }

    [Fact]
    public async Task Startup_RestoresVolumeAndBalanceToEngineAndSnapshot()
    {
        var session = PlaybackSessionState.Initial with { Volume = 0.4f, Balance = 0.25f };
        await using var fixture = new Fixture(PlaylistOf("p", 3), session);

        Assert.Equal(0.4f, fixture.Engine.Volume);
        Assert.Equal(0.25f, fixture.Engine.Balance);
        Assert.Equal(0.4f, fixture.Controller.Snapshot.Volume);
        Assert.Equal(0.25f, fixture.Controller.Snapshot.Balance);
    }

    [Fact]
    public async Task GetSessionState_HasCurrentVolumeAndBalance()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));

        fixture.Controller.SetVolume(0.3f);
        fixture.Controller.SetBalance(-0.6f);
        await fixture.SettleAsync();

        var state = fixture.Controller.GetSessionState();
        Assert.Equal(0.3f, state.Volume);
        Assert.Equal(-0.6f, state.Balance);
    }

    [Fact]
    public async Task Startup_WithLastTrack_CanSeekWhileStopped()
    {
        var playlist = PlaylistOf("p", 3);
        var session = PlaybackSessionState.Initial with
        {
            Selection = TrackSelectionState.Empty with { History = PlaybackHistory.Empty.Record(playlist.Tracks[0]) },
            ResumePosition = TimeSpan.FromSeconds(38),
        };
        await using var fixture = new Fixture(playlist, session);

        Assert.True(fixture.Controller.Snapshot.CanSeek);
        Assert.Equal(TimeSpan.FromSeconds(38), fixture.Controller.Snapshot.Position);

        fixture.Controller.Seek(TimeSpan.FromSeconds(50));
        await fixture.SettleAsync();
        Assert.Equal(TimeSpan.FromSeconds(50), fixture.Controller.Snapshot.Position);

        fixture.Controller.Play();
        await fixture.SettleAsync();
        Assert.Equal(TimeSpan.FromSeconds(50), fixture.Engine.Prepared[^1].StartPosition);
    }

    [Fact]
    public void FromSession_WithoutPlaylists_CreatesOneEmptyPlaylist()
    {
        var session = new SessionSnapshot(PlaylistSet.Empty, PlaybackSessionState.Initial with { ResumePosition = TimeSpan.FromSeconds(5) });

        var startup = PlayerStartup.FromSession(session, "Playlist");

        var playlist = Assert.Single(startup.Playlists.Playlists);
        Assert.Equal("Playlist", playlist.Name);
        Assert.True(playlist.IsEmpty);
        Assert.Same(session.State, startup.Session);
    }

    [Fact]
    public void FromSession_WithPlaylists_KeepsThem()
    {
        var playlists = new PlaylistSet([PlaylistOf("p", 2)]);

        var startup = PlayerStartup.FromSession(new SessionSnapshot(playlists, PlaybackSessionState.Initial), "Playlist");

        Assert.Same(playlists, startup.Playlists);
    }

    [Fact]
    public async Task StateChanged_IsRaisedOnEventContext()
    {
        var context = new RecordingSynchronizationContext();
        await using var fixture = new Fixture(PlaylistOf("p", 3), context: context);
        var raised = 0;
        fixture.Controller.StateChanged += (_, _) => raised++;

        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal(0, raised);
        Assert.True(context.PostedCount > 0);

        context.RunAll();
        Assert.True(raised > 0);
    }

    [Fact]
    public async Task UpdateTracks_ChangesMetadataInPlaylistsQueueAndDisplay_WithoutTouchingPlayback()
    {
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        fixture.Controller.Enqueue(playlist.Tracks[2]);
        await fixture.SettleAsync();
        var prepared = fixture.Engine.Prepared.Count;

        fixture.Controller.UpdateTracks(
        [
            playlist.Tracks[0] with { Title = "First", Duration = TimeSpan.FromMinutes(3) },
            playlist.Tracks[2] with { Title = "Third" },
            Song("unknown") with { Title = "Ignored" },
        ]);
        await fixture.SettleAsync();

        var snapshot = fixture.Controller.Snapshot;
        Assert.Equal(["First", "p2", "Third"], snapshot.Playlists[0].Tracks.Select(Title));
        Assert.Equal("Third", Title(snapshot.Queue.Tracks[0]));
        Assert.Equal("First", snapshot.Track!.Title);
        Assert.Equal(prepared, fixture.Engine.Prepared.Count);
        Assert.Equal("p1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task UpdateTracks_NothingChanged_DoesNotPublish()
    {
        var context = new RecordingSynchronizationContext();
        var playlist = PlaylistOf("p", 2);
        await using var fixture = new Fixture(playlist, context: context);
        var raised = 0;
        fixture.Controller.StateChanged += (_, _) => raised++;
        context.RunAll();

        fixture.Controller.UpdateTracks([playlist.Tracks[0], Song("other") with { Title = "x" }]);
        await fixture.SettleAsync();
        context.RunAll();

        Assert.Equal(0, raised);
    }

    [Fact]
    public async Task RemoveTracks_RemovesOnlyTheGivenTracks()
    {
        var playlist = PlaylistOf("p", 4);
        await using var fixture = new Fixture(playlist);

        fixture.Controller.RemoveTracks(playlist.Id, [playlist.Tracks[0].Id, playlist.Tracks[2].Id]);
        await fixture.SettleAsync();

        Assert.Equal(["p2", "p4"], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task RemoveTracks_AfterAddTracks_DoesNotLoseAddedTracks()
    {
        // Obe komande idu istim redom na niti kontrolera, pa izmena ne gazi prethodnu (za razliku od SetPlaylists sa starim snimkom).
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);

        fixture.Controller.AddTracks(playlist.Id, Songs("n", 2));
        fixture.Controller.RemoveTracks(playlist.Id, [playlist.Tracks[1].Id]);
        await fixture.SettleAsync();

        Assert.Equal(["p1", "p3", "n1", "n2"], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task RemoveTracks_PlayingTrack_KeepsPlayingIt()
    {
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);
        await fixture.PlayAsync();

        fixture.Controller.RemoveTracks(playlist.Id, [playlist.Tracks[0].Id]);
        await fixture.SettleAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);
        Assert.Equal(["p2", "p3"], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task MoveTracks_MovesGroupKeepingItsOrder()
    {
        var playlist = PlaylistOf("p", 5);
        await using var fixture = new Fixture(playlist);

        fixture.Controller.MoveTracks(playlist.Id, [playlist.Tracks[0].Id, playlist.Tracks[1].Id], 5);
        await fixture.SettleAsync();

        Assert.Equal(["p3", "p4", "p5", "p1", "p2"], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task MoveTracks_InsertIndexPastEnd_MovesToEnd()
    {
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);

        fixture.Controller.MoveTracks(playlist.Id, [playlist.Tracks[0].Id], 100);
        await fixture.SettleAsync();

        Assert.Equal(["p2", "p3", "p1"], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task MoveTracks_WithoutShuffle_NextTrackFollowsNewOrder()
    {
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);
        await fixture.PlayAsync();

        fixture.Controller.MoveTracks(playlist.Id, [playlist.Tracks[2].Id], 1);
        await fixture.SettleAsync();
        fixture.Controller.Next();
        await fixture.SettleAsync();

        Assert.Equal("p3", fixture.PlayingTitle);
    }

    [Fact]
    public async Task SortPlaylist_ChangesOrderAtOnce_PlayingTrackStaysCurrent_NextFollowsNewOrder()
    {
        var playlist = PlaylistOf("p", 5);
        await using var fixture = new Fixture(playlist);
        await fixture.PlayAsync();
        var playing = fixture.Controller.Snapshot.Track;

        fixture.Controller.SortPlaylist(playlist.Id, PlaylistSortOrder.Reverse);
        await fixture.SettleAsync();

        Assert.Equal(["p5", "p4", "p3", "p2", "p1"], fixture.FirstPlaylist.Tracks.Select(Title));
        Assert.Equal(playing, fixture.Controller.Snapshot.Track);
        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);

        // p1 je sada poslednja, pa bez shuffle-a dolazi prva neodsvirana u novom redosledu.
        fixture.Controller.Next();
        await fixture.SettleAsync();
        Assert.Equal("p5", fixture.PlayingTitle);
    }

    [Fact]
    public async Task SortPlaylist_ByTitle_RestoresNaturalOrder()
    {
        var playlist = PlaylistOf("p", 12);
        await using var fixture = new Fixture(playlist);

        fixture.Controller.SortPlaylist(playlist.Id, PlaylistSortOrder.Reverse);
        fixture.Controller.SortPlaylist(playlist.Id, PlaylistSortOrder.Title);
        await fixture.SettleAsync();

        Assert.Equal([.. Enumerable.Range(1, 12).Select(i => $"p{i}")], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task Undo_RestoresPlaylistAndQueue_StepByStep()
    {
        var playlist = PlaylistOf("p", 4);
        await using var fixture = new Fixture(playlist);
        Assert.False(fixture.Controller.Snapshot.CanUndo);

        fixture.Controller.RemoveTracks(playlist.Id, [playlist.Tracks[1].Id]);
        await fixture.SettleAsync();
        fixture.Time.Advance(TimeSpan.FromSeconds(1));
        fixture.Controller.Enqueue(playlist.Tracks[3]);
        await fixture.SettleAsync();
        Assert.True(fixture.Controller.Snapshot.CanUndo);

        fixture.Controller.Undo();
        await fixture.SettleAsync();
        Assert.Empty(fixture.Controller.Snapshot.Queue.Tracks);
        Assert.Equal(["p1", "p3", "p4"], fixture.FirstPlaylist.Tracks.Select(Title));

        fixture.Controller.Undo();
        await fixture.SettleAsync();
        Assert.Equal(["p1", "p2", "p3", "p4"], fixture.FirstPlaylist.Tracks.Select(Title));
        Assert.False(fixture.Controller.Snapshot.CanUndo);

        fixture.Controller.Undo();
        await fixture.SettleAsync();
        Assert.Equal(4, fixture.FirstPlaylist.Count);
    }

    [Fact]
    public async Task Undo_QuickSuccessiveEdits_AreOneStep()
    {
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);

        foreach (var track in playlist.Tracks)
        {
            fixture.Controller.Enqueue(track);
        }

        fixture.Controller.SortPlaylist(playlist.Id, PlaylistSortOrder.Reverse);
        await fixture.SettleAsync();

        fixture.Controller.Undo();
        await fixture.SettleAsync();

        Assert.Empty(fixture.Controller.Snapshot.Queue.Tracks);
        Assert.Equal(["p1", "p2", "p3"], fixture.FirstPlaylist.Tracks.Select(Title));
        Assert.False(fixture.Controller.Snapshot.CanUndo);
    }

    [Fact]
    public async Task Undo_ClearAll_BringsBackPlaylists_KeepsNewerMetadata()
    {
        var playlist = PlaylistOf("p", 2);
        await using var fixture = new Fixture(playlist);
        fixture.Controller.UpdateTracks([playlist.Tracks[0] with { Title = "Tagged" }]);
        fixture.Controller.ClearAll();
        await fixture.SettleAsync();
        Assert.Equal(0, fixture.FirstPlaylist.Count);

        fixture.Controller.Undo();
        await fixture.SettleAsync();

        Assert.Equal(["Tagged", "p2"], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task MetadataAndPlayback_AreNotUndoSteps()
    {
        var playlist = PlaylistOf("p", 2);
        await using var fixture = new Fixture(playlist);

        fixture.Controller.UpdateTracks([playlist.Tracks[0] with { Title = "Tagged" }]);
        await fixture.PlayAsync();

        Assert.False(fixture.Controller.Snapshot.CanUndo);
    }

    [Fact]
    public async Task SortPlaylist_UnknownOrder_Throws()
    {
        var playlist = PlaylistOf("p", 2);
        await using var fixture = new Fixture(playlist);

        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Controller.SortPlaylist(playlist.Id, (PlaylistSortOrder)99));
    }

    [Fact]
    public async Task MoveTracksInQueue_MovesGroupToEnd()
    {
        var playlist = PlaylistOf("p", 4);
        await using var fixture = new Fixture(playlist);
        foreach (var track in playlist.Tracks)
        {
            fixture.Controller.Enqueue(track);
        }

        fixture.Controller.MoveTracksInQueue([playlist.Tracks[0].Id, playlist.Tracks[1].Id], 4);
        await fixture.SettleAsync();

        Assert.Equal(["p3", "p4", "p1", "p2"], fixture.Controller.Snapshot.Queue.Tracks.Select(Title));
    }

    [Fact]
    public async Task AddPlaylist_AppendsAtEndOfTransitionOrder()
    {
        await using var fixture = new Fixture(PlaylistOf("a", 2));
        var added = PlaylistOf("b", 3);

        fixture.Controller.AddPlaylist(added);
        await fixture.SettleAsync();

        var playlists = fixture.Controller.Snapshot.Playlists;
        Assert.Equal(2, playlists.Count);
        Assert.Equal(added.Id, playlists[1].Id);
        Assert.Equal(2, fixture.Controller.Snapshot.Transition.Weights.Count);
    }

    [Fact]
    public async Task RemovePlaylist_RemovesItFromSet()
    {
        var first = PlaylistOf("a", 2);
        var second = PlaylistOf("b", 2);
        await using var fixture = new Fixture(new PlaylistSet([first, second]));

        fixture.Controller.RemovePlaylist(first.Id);
        await fixture.SettleAsync();

        Assert.Equal([second.Id], fixture.Controller.Snapshot.Playlists.Playlists.Select(playlist => playlist.Id));
    }

    [Fact]
    public async Task RenamePlaylist_ChangesNameOnly()
    {
        var playlist = PlaylistOf("a", 2);
        await using var fixture = new Fixture(playlist);

        fixture.Controller.RenamePlaylist(playlist.Id, "  Novo ime ");
        await fixture.SettleAsync();

        Assert.Equal("Novo ime", fixture.FirstPlaylist.Name);
        Assert.Equal(["a1", "a2"], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task MovePlaylist_ChangesTransitionOrder()
    {
        var first = PlaylistOf("a", 2);
        var second = PlaylistOf("b", 2);
        var third = PlaylistOf("c", 2);
        await using var fixture = new Fixture(new PlaylistSet([first, second, third]));

        fixture.Controller.MovePlaylist(third.Id, 0);
        await fixture.SettleAsync();

        Assert.Equal(
            [third.Id, first.Id, second.Id],
            fixture.Controller.Snapshot.Playlists.Playlists.Select(playlist => playlist.Id));
    }

    [Fact]
    public async Task PlaylistCommands_UnknownPlaylist_AreIgnoredAndPlayerKeepsWorking()
    {
        await using var fixture = new Fixture(PlaylistOf("a", 2));
        var unknown = PlaylistId.New();

        fixture.Controller.RemoveTracks(unknown, [Song("x").Id]);
        fixture.Controller.RemovePlaylist(unknown);
        fixture.Controller.MovePlaylist(unknown, 0);
        fixture.Controller.RenamePlaylist(unknown, "x");
        await fixture.SettleAsync();

        Assert.Equal(["a1", "a2"], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task PlaylistCommands_InvalidArguments_ThrowOnCallingThread()
    {
        await using var fixture = new Fixture(PlaylistOf("a", 2));

        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Controller.MoveTracks(PlaylistId.New(), [], -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Controller.MovePlaylist(PlaylistId.New(), -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Controller.MoveTracksInQueue([], -1));
        Assert.Throws<ArgumentException>(() => fixture.Controller.RenamePlaylist(PlaylistId.New(), " "));
    }

    [Fact]
    public async Task AddTracks_WhilePlaying_AppendsWithoutInterrupting()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 2));
        await fixture.PlayAsync();

        fixture.Controller.AddTracks(fixture.FirstPlaylist.Id, Songs("n", 2));
        await fixture.SettleAsync();

        Assert.Equal(["p1", "p2", "n1", "n2"], fixture.FirstPlaylist.Tracks.Select(Title));
        Assert.Single(fixture.Engine.Played);
        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(["p1", "p2", "n1", "n2"], await fixture.PlayThroughAsync(4));
    }

    [Fact]
    public async Task AddTracks_SameTrackTwice_IsAddedOnce()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 2));
        var song = Song("n1");

        fixture.Controller.AddTracks(fixture.FirstPlaylist.Id, [song, song]);
        fixture.Controller.AddTracks(fixture.FirstPlaylist.Id, [song]);
        await fixture.SettleAsync();

        Assert.Equal(["p1", "p2", "n1"], fixture.FirstPlaylist.Tracks.Select(Title));
    }

    [Fact]
    public async Task AddTracks_WithShuffle_KeepsAlreadyPickedNextTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 6));
        fixture.Controller.SetShuffle(true);
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        var preloaded = fixture.Engine.Prepared[1];

        fixture.Controller.AddTracks(fixture.FirstPlaylist.Id, Songs("n", 3));
        await fixture.SettleAsync();
        await fixture.EndCurrentAsync();

        Assert.False(preloaded.IsDisposed);
        Assert.Same(preloaded, fixture.Engine.Current);
    }

    [Fact]
    public async Task AddTracks_WithShuffle_NewTracksPlayInCurrentCycle()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 5), shuffleRandom: new Random(3));
        fixture.Controller.SetShuffle(true);
        await fixture.PlayAsync();
        var first = await fixture.PlayThroughAsync(2);

        fixture.Controller.AddTracks(fixture.FirstPlaylist.Id, Songs("n", 2));
        await fixture.SettleAsync();
        var rest = await fixture.PlayThroughAsync(5);

        // Ostatak ciklusa: tri neodsvirane stare pesme i dve nove, svaka tačno jednom.
        string[] all = [.. first, .. rest];
        Assert.Equal(7, all.Distinct().Count());
        Assert.Contains("n1", rest);
        Assert.Contains("n2", rest);
    }

    [Fact]
    public async Task AddTracks_WithoutShuffle_AfterLastTrackWithRepeat_PlaysNewTrackBeforeStartingOver()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 2));
        fixture.Controller.SetRepeat(true);
        await fixture.PlayAsync();
        await fixture.EndCurrentAsync();
        await fixture.PreloadAsync();

        fixture.Controller.AddTracks(fixture.FirstPlaylist.Id, [Song("n1")]);
        await fixture.SettleAsync();
        await fixture.EndCurrentAsync();

        Assert.Equal("n1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task AddTracks_ToUnknownPlaylist_IsIgnored()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 2));

        fixture.Controller.AddTracks(PlaylistOf("x", 1).Id, [Song("n1")]);
        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal(2, fixture.FirstPlaylist.Count);
        Assert.Equal("p1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task AddTracks_ToEmptyPlaylistWithShuffle_PlayStartsWithRandomTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 0), shuffleRandom: FixedRandom.Last);
        fixture.Controller.SetShuffle(true);

        fixture.Controller.AddTracks(fixture.FirstPlaylist.Id, Songs("n", 5));
        fixture.Controller.Play();
        await fixture.SettleAsync();

        Assert.Equal("n5", fixture.PlayingTitle);
    }

    [Fact]
    public async Task SetShuffle_AfterSongsWereAdded_NextTrackIsRandom()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 10), shuffleRandom: FixedRandom.Last);
        await fixture.PlayAsync();

        fixture.Controller.SetShuffle(true);
        await fixture.SettleAsync();
        await fixture.EndCurrentAsync();

        Assert.Equal("p10", fixture.PlayingTitle);
    }

    [Fact]
    public async Task SetShuffle_AfterWholeListPlayedInOrder_DoesNotRepeatThatOrder()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 8), shuffleRandom: new Random(5));
        fixture.Controller.SetRepeat(true);
        await fixture.PlayAsync();
        var inOrder = await fixture.PlayThroughAsync(8);

        fixture.Controller.SetShuffle(true);
        await fixture.SettleAsync();
        var shuffled = await fixture.PlayThroughAsync(8);

        Assert.Equal([.. Enumerable.Range(1, 8).Select(i => $"p{i}")], inOrder);
        Assert.Equal(inOrder.Order(), shuffled.Order());
        Assert.NotEqual(inOrder, shuffled);
    }

    [Fact]
    public async Task Shuffle_EveryPassThroughListHasNewOrder()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 6), shuffleRandom: new Random(11));
        fixture.Controller.SetShuffle(true);
        fixture.Controller.SetRepeat(true);
        await fixture.PlayAsync();

        var passes = new List<List<string>>();
        for (var pass = 0; pass < 4; pass++)
        {
            passes.Add(await fixture.PlayThroughAsync(6));
        }

        Assert.All(passes, pass => Assert.Equal(6, pass.Distinct().Count()));
        Assert.True(passes.Skip(1).Count(pass => !pass.SequenceEqual(passes[0])) >= 2);
    }

    [Fact]
    public async Task Shuffle_RepeatOff_StopsAfterEveryTrackPlayedOnce()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 5), shuffleRandom: new Random(2));
        fixture.Controller.SetShuffle(true);
        await fixture.PlayAsync();

        var played = await fixture.PlayThroughAsync(5);

        Assert.Equal(5, played.Distinct().Count());
        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);
        Assert.Equal(5, fixture.Engine.Played.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Play_AfterListEnded_StartsNewPass(bool shuffle)
    {
        await using var fixture = new Fixture(PlaylistOf("p", 4), shuffleRandom: new Random(4));
        fixture.Controller.SetShuffle(shuffle);
        await fixture.PlayAsync();
        var firstPass = await fixture.PlayThroughAsync(4);

        fixture.Controller.Play();
        await fixture.SettleAsync();
        var secondPass = await fixture.PlayThroughAsync(4);

        Assert.Equal(firstPass.Order(), secondPass.Order());
        if (!shuffle)
        {
            Assert.Equal(firstPass, secondPass);
        }

        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);
    }

    [Fact]
    public async Task ClearAll_StopsAndShowsNothing()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        fixture.Controller.Enqueue(Song("q"));
        await fixture.PlayAsync();

        fixture.Controller.ClearAll();
        await fixture.SettleAsync();

        var snapshot = fixture.Controller.Snapshot;
        Assert.Equal(PlayerStatus.Stopped, snapshot.Status);
        Assert.Null(snapshot.Track);
        Assert.False(snapshot.CanSeek);
        Assert.Empty(snapshot.Queue.Tracks);
        Assert.Single(snapshot.Playlists.Playlists);
        Assert.Empty(fixture.FirstPlaylist.Tracks);
        Assert.Empty(fixture.HistoryTitles);
        Assert.Equal(1, fixture.Engine.StopCount);

        fixture.Controller.Play();
        await fixture.SettleAsync();
        Assert.Null(fixture.Controller.Snapshot.Track);

        fixture.Controller.AddTracks(fixture.FirstPlaylist.Id, Songs("n", 2));
        fixture.Controller.Play();
        await fixture.SettleAsync();
        Assert.Equal("n1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task ClearPlaylist_CurrentTrackFinishesThenPlayerStops()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();

        fixture.Controller.ClearPlaylist(fixture.FirstPlaylist.Id);
        await fixture.SettleAsync();

        Assert.Empty(fixture.FirstPlaylist.Tracks);
        Assert.Equal("p1", fixture.PlayingTitle);

        await fixture.EndCurrentAsync();
        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);

        fixture.Controller.AddTracks(fixture.FirstPlaylist.Id, Songs("n", 2));
        fixture.Controller.Play();
        await fixture.SettleAsync();
        Assert.Equal("n1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task DisposeAsync_ClosesPreloadAndRejectsCommands()
    {
        var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();

        await fixture.DisposeAsync();

        Assert.True(fixture.Engine.Prepared[1].IsDisposed);
        Assert.Throws<ObjectDisposedException>(fixture.Controller.Play);
    }

    [Fact]
    public async Task Normalization_UnmeasuredTrack_WaitsForMeasurement_StartsAtRightLevel()
    {
        var loudness = new FakeLoudnessProvider();
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        await UseTargetNormalizationAsync(fixture);

        // Pesma ne kreće dok merenje traje (u roku), pa ne svira preglasno pa tiše.
        fixture.Controller.Play();
        await fixture.SettleAsync();
        await fixture.WaitUntilAsync(() => loudness.Requests.Contains(PathOf("p1")));
        await fixture.SettleAsync();
        Assert.Null(fixture.Engine.Current);
        Assert.Equal(PlayerStatus.Loading, fixture.Controller.Snapshot.Status);

        loudness.Complete(PathOf("p1"), new TrackLoudness(-9.5, 1.0));
        await fixture.WaitUntilAsync(() => fixture.Engine.Current is not null);

        var track = fixture.Engine.Current!;
        Assert.Equal(-8.5, track.GainWhenStarted!.Value, 1e-9);
        Assert.Equal(-8.5, Assert.Single(track.GainHistory), 1e-9);
    }

    [Fact]
    public async Task Normalization_PlaylistTracks_AreMeasuredAhead_OpenPlaylistFirst()
    {
        var loudness = new FakeLoudnessProvider();
        var first = PlaylistOf("a", 2);
        var second = PlaylistOf("b", 2);
        await using var fixture = new Fixture(new PlaylistSet([first, second]), loudness: loudness);

        fixture.Controller.SetOpenPlaylist(second.Id);
        fixture.Controller.AddTracks(second.Id, [Song("b3")]);
        await fixture.SettleAsync();

        var last = loudness.Prefetched[^1];
        Assert.Equal([PathOf("b1"), PathOf("b2"), PathOf("b3"), PathOf("a1"), PathOf("a2")], last);
    }

    [Fact]
    public async Task Normalization_CachedLoudness_GainIsSetBeforeTrackStarts()
    {
        var loudness = new FakeLoudnessProvider();
        loudness.Known[PathOf("p1")] = new TrackLoudness(-24, 0.1);
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        await UseTargetNormalizationAsync(fixture);

        await fixture.PlayAsync();

        var track = fixture.Engine.Current!;
        Assert.Equal(6, track.GainWhenStarted!.Value, 1e-9);
        Assert.Equal(6, Assert.Single(track.GainHistory), 1e-9);
    }

    [Fact]
    public async Task Normalization_MeasurementLongerThanWait_StartsAtZero_GainChangesWhilePlaying()
    {
        var loudness = new FakeLoudnessProvider();
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        await UseTargetNormalizationAsync(fixture);
        await fixture.PlayPastLoudnessWaitAsync();
        var track = fixture.Engine.Current!;
        Assert.Equal(0, track.GainWhenStarted);

        loudness.Complete(PathOf("p1"), new TrackLoudness(-9.5, 1.0));
        await fixture.WaitUntilAsync(() => track.GainHistory.Count == 2);

        Assert.Equal(2, track.GainHistory.Count);
        Assert.Equal(0, track.GainHistory[0]);
        Assert.Equal(-8.5, track.GainHistory[1], 1e-9);
        Assert.Equal("p1", fixture.PlayingTitle);
    }

    [Fact]
    public async Task Normalization_PreloadedTrack_GetsGainBeforeItIsScheduled()
    {
        var loudness = new FakeLoudnessProvider();
        loudness.Known[PathOf("p1")] = new TrackLoudness(-18, 0.5);
        loudness.Known[PathOf("p2")] = new TrackLoudness(-20, 0.1);
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        await UseTargetNormalizationAsync(fixture);
        await fixture.PlayAsync();

        await fixture.PreloadAsync();

        var scheduled = fixture.Engine.Scheduled!;
        Assert.Equal("p2", TitleOf(scheduled));
        Assert.Equal(2, scheduled.GainWhenStarted!.Value, 1e-9);
    }

    [Fact]
    public async Task Normalization_SettingsChange_AppliesToCurrentTrackImmediately()
    {
        var loudness = new FakeLoudnessProvider();
        loudness.Known[PathOf("p1")] = new TrackLoudness(-24, 0.1);
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        await UseTargetNormalizationAsync(fixture);
        await fixture.PlayAsync();
        var track = fixture.Engine.Current!;

        fixture.Settings.Set(NormalizationEnabledSetting.Instance, false);
        await fixture.SettleAsync();
        Assert.Equal(0, track.GainDecibels);

        fixture.Settings.Set(NormalizationEnabledSetting.Instance, true);
        fixture.Settings.Set(NormalizationTargetSetting.Instance, -14);
        await fixture.SettleAsync();
        Assert.Equal(10, track.GainDecibels, 1e-9);

        fixture.Settings.Set(NormalizationMaxBoostSetting.Instance, 3);
        await fixture.SettleAsync();
        Assert.Equal(3, track.GainDecibels, 1e-9);
    }

    [Fact]
    public async Task Normalization_TrackThatLeft_StopsMeasurementAndIgnoresLateResult()
    {
        var loudness = new FakeLoudnessProvider();
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        await fixture.PlayPastLoudnessWaitAsync();
        var first = fixture.Engine.Current!;

        fixture.Controller.Next();
        await fixture.SettleAsync();
        fixture.Time.Advance(PlayerController.LoudnessWaitTimeout);
        await fixture.WaitUntilAsync(() => fixture.PlayingTitle == "p2");

        Assert.Equal("p2", fixture.PlayingTitle);
        Assert.True(loudness.TokenFor(PathOf("p1")).IsCancellationRequested);
        Assert.False(loudness.TokenFor(PathOf("p2")).IsCancellationRequested);

        loudness.Complete(PathOf("p1"), new TrackLoudness(-9, 1.0));
        await fixture.SettleAsync();
        Assert.Equal([0.0], first.GainHistory);
        Assert.Equal([0.0], fixture.Engine.Current!.GainHistory);
    }

    [Fact]
    public async Task Normalization_Stop_StopsMeasurementOfCurrentTrack()
    {
        var loudness = new FakeLoudnessProvider();
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        await fixture.PlayAsync();

        fixture.Controller.Stop();
        await fixture.SettleAsync();

        Assert.True(loudness.TokenFor(PathOf("p1")).IsCancellationRequested);
    }

    [Fact]
    public async Task Normalization_ProviderFailure_TrackPlaysAtZeroDecibels()
    {
        var loudness = new FakeLoudnessProvider();
        loudness.FailingPaths.Add(PathOf("p1"));
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);

        await fixture.PlayAsync();

        Assert.Equal("p1", fixture.PlayingTitle);
        Assert.Equal(0, fixture.Engine.Current!.GainWhenStarted);
    }

    [Fact]
    public async Task Normalization_WithoutProvider_TracksPlayAtZeroDecibels()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));

        await fixture.PlayAsync();

        Assert.Equal(0, fixture.Engine.Current!.GainWhenStarted);
    }

    [Fact]
    public async Task Normalization_MatchPrevious_NextTrackSoundsLikeThePreviousOne()
    {
        var loudness = new FakeLoudnessProvider();
        loudness.Known[PathOf("p1")] = new TrackLoudness(-24, 0.1);
        loudness.Known[PathOf("p2")] = new TrackLoudness(-12, 0.9);
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        fixture.Controller.SetVolume(0.5f);
        await fixture.SettleAsync();
        await fixture.PlayAsync();

        // Prva pesma nema prethodnu, pa svira kako jeste; glasna druga se stišava na tihu prvu.
        Assert.Equal(0, fixture.Engine.Current!.GainWhenStarted);
        await fixture.PreloadAsync();
        Assert.Equal(-12, fixture.Engine.Scheduled!.GainWhenStarted!.Value, 1e-9);
    }

    [Fact]
    public async Task Normalization_MatchPrevious_UserAdjustsSliderAfterNextIsPrepared_NextMatchesWhatIsHeardNow()
    {
        var loudness = new FakeLoudnessProvider();
        loudness.Known[PathOf("p1")] = new TrackLoudness(-24, 0.1);
        loudness.Known[PathOf("p2")] = new TrackLoudness(-12, 0.9);
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        fixture.Controller.SetVolume(0.5f);
        await fixture.SettleAsync();
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        var current = fixture.Engine.Current!;
        var next = fixture.Engine.Scheduled!;
        Assert.Equal(-12, next.GainDecibels, 1e-9);

        // Korisnik stiša prvu pesmu (ona nema ispravku): nivo je sada to što čuje, pa se sledeća izjednačava sa njim
        // na novom položaju slajdera, a ne na starom (bez ponovnog računanja bilo bi −24 dB).
        fixture.Controller.SetVolume(0.25f);
        await fixture.SettleAsync();

        Assert.Equal(0, current.GainDecibels, 1e-9);
        Assert.Equal(-12, next.GainDecibels, 1e-9);
    }

    [Fact]
    public async Task Normalization_GainFollowsVolumeSlider_FullLevelAtTheTop()
    {
        var loudness = new FakeLoudnessProvider();
        loudness.Known[PathOf("p1")] = new TrackLoudness(-24, 0.1);
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        await UseTargetNormalizationAsync(fixture);
        await fixture.PlayAsync();
        var track = fixture.Engine.Current!;
        Assert.Equal(6, track.GainDecibels, 1e-9);

        // Na vrhu svaka pesma svira punom jačinom; na četvrtini (dvostruko tiše u dB) ispravka je dvostruka.
        fixture.Controller.SetVolume(1f);
        await fixture.SettleAsync();
        Assert.Equal(0, track.GainDecibels, 1e-9);

        fixture.Controller.SetVolume(0.25f);
        await fixture.SettleAsync();
        Assert.Equal(12, track.GainDecibels, 1e-9);

        fixture.Controller.SetVolume(0.5f);
        await fixture.SettleAsync();
        Assert.Equal(6, track.GainDecibels, 1e-9);
    }

    [Fact]
    public async Task Normalization_SliderAtTheTop_NoCorrection()
    {
        var loudness = new FakeLoudnessProvider();
        loudness.Known[PathOf("p1")] = new TrackLoudness(-24, 0.1);
        await using var fixture = new Fixture(PlaylistOf("p", 3), loudness: loudness);
        fixture.Settings.Set(NormalizationModeSetting.Instance, NormalizationMode.Target);

        await fixture.PlayAsync();

        Assert.Equal(0, fixture.Engine.Current!.GainWhenStarted);
    }

    // Normalizacija na cilj, uz slajder na pola: tamo je ispravka tačna (na vrhu je po definiciji nema).
    private static async Task UseTargetNormalizationAsync(Fixture fixture)
    {
        fixture.Settings.Set(NormalizationModeSetting.Instance, NormalizationMode.Target);
        fixture.Controller.SetVolume(0.5f);
        await fixture.SettleAsync();
    }

    private static string PathOf(string name) => ((LocalFileLocation)Song(name).Location).Path;

    private static string TitleOf(FakeEngineTrack track) => Path.GetFileNameWithoutExtension(track.Media.FilePath);

    private static string[] QueueTitles(Fixture fixture) => [.. fixture.Controller.Snapshot.Queue.Tracks.Select(Title)];

    /// <summary>Kontroler sa lažnim engine-om, lažnim vremenom i podrazumevanim podešavanjima.</summary>
    private sealed class Fixture : IAsyncDisposable
    {
        private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(10);

        public Fixture(
            Playlist playlist,
            PlaybackSessionState? session = null,
            SynchronizationContext? context = null,
            Random? shuffleRandom = null,
            FakeLoudnessProvider? loudness = null,
            IMediaResolver? resolver = null)
            : this(new PlaylistSet([playlist]), session, context, shuffleRandom, loudness, resolver)
        {
        }

        public Fixture(
            PlaylistSet playlists,
            PlaybackSessionState? session = null,
            SynchronizationContext? context = null,
            Random? shuffleRandom = null,
            FakeLoudnessProvider? loudness = null,
            IMediaResolver? resolver = null)
        {
            Settings = new SettingsService(new SettingsCatalog(PlaybackSettings.All), new FakeSettingsStore(), Time);
            Controller = new PlayerController(
                Engine,
                resolver ?? new MediaResolverChain([LocalFileMediaResolver.Instance]),
                new NextTrackSelector(new AutoTrackSelector(
                    DeficitPlaylistPicker.Instance,
                    new ShuffleTrackOrderPolicy(shuffleRandom ?? new Random(1)),
                    SequentialTrackOrderPolicy.Instance)),
                Settings,
                Time,
                new PlayerStartup(playlists, session ?? PlaybackSessionState.Initial),
                context,
                loudness: loudness);
        }

        public FakeTimeProvider Time { get; } = new();

        public FakePlaybackEngine Engine { get; } = new();

        public SettingsService Settings { get; }

        public PlayerController Controller { get; }

        public string? PlayingTitle => Engine.Current is { } current ? TitleOf(current) : null;

        public string[] HistoryTitles => [.. Controller.GetSessionState().Selection.History.Entries.Select(Title)];

        public Playlist FirstPlaylist => Controller.Snapshot.Playlists[0];

        /// <summary>Pušta pesme do kraja jednu po jednu i vraća naslove onih koje su svirale.</summary>
        public async Task<List<string>> PlayThroughAsync(int count)
        {
            var titles = new List<string>();
            for (var i = 0; i < count; i++)
            {
                titles.Add(PlayingTitle!);
                await EndCurrentAsync();
            }

            return titles;
        }

        public Task SettleAsync() => Controller.FlushAsync();

        public async Task PlayAsync()
        {
            Controller.Play();
            await SettleAsync();
        }

        /// <summary>Play kad merenje glasnoće ne stigne: pesma kreće posle roka čekanja (sa 0 dB).</summary>
        public async Task PlayPastLoudnessWaitAsync()
        {
            Controller.Play();
            await SettleAsync();
            Time.Advance(PlayerController.LoudnessWaitTimeout);
            await WaitUntilAsync(() => Engine.Current is not null);
        }

        public async Task EndCurrentAsync()
        {
            Engine.EndTrack(Engine.Current!);
            await SettleAsync();
        }

        public async Task TickAsync()
        {
            Time.Advance(PlayerController.TickInterval);
            await SettleAsync();
        }

        /// <summary>Pomera trenutnu pesmu blizu kraja i pušta tajmer, pa kontroler učita sledeću unapred.</summary>
        public async Task PreloadAsync()
        {
            var prepared = Engine.Prepared.Count;
            Engine.Current!.Position = NearEnd;
            await TickAsync();
            Assert.Equal(prepared + 1, Engine.Prepared.Count);
        }

        public async Task WaitUntilAsync(Func<bool> condition)
        {
            using var timeout = new CancellationTokenSource(WaitTimeout);
            while (!condition())
            {
                await Task.Delay(1, timeout.Token);
                await SettleAsync();
            }
        }

        public async ValueTask DisposeAsync()
        {
            await Controller.DisposeAsync();
            await Settings.DisposeAsync();
        }
    }

    private const string YouTubeFileName = "yt-dQw4w9WgXcQ";

    private static readonly Track YouTubeSong =
        new(YouTubeLocation.FromVideoId("dQw4w9WgXcQ")) { Title = "YouTube pesma", Duration = TimeSpan.FromMinutes(3) };

    /// <summary>Resolver kao u programu: lokalni fajl sa svoje putanje, YouTube video iz keša (ovde izmišljena putanja).</summary>
    private sealed class AnyLocationResolver : IMediaResolver
    {
        public TimeSpan PreparationLeadTime => TimeSpan.FromSeconds(60);

        public bool CanResolve(MediaLocation location) => true;

        public Task<PlayableMedia> ResolveAsync(MediaLocation location, CancellationToken cancellationToken = default) =>
            location is YouTubeLocation video
                ? Task.FromResult(new PlayableMedia($@"C:\Cache\yt-{video.VideoId}.m4a"))
                : LocalFileMediaResolver.Instance.ResolveAsync(location, cancellationToken);
    }

    /// <summary>Lokalni resolver kome priprema traje (kao YouTube): traži dodatno vreme pre kraja pesme.</summary>
    private sealed class LeadTimeResolver(TimeSpan leadTime) : IMediaResolver
    {
        public TimeSpan PreparationLeadTime => leadTime;

        public bool CanResolve(MediaLocation location) => LocalFileMediaResolver.Instance.CanResolve(location);

        public Task<PlayableMedia> ResolveAsync(MediaLocation location, CancellationToken cancellationToken = default) =>
            LocalFileMediaResolver.Instance.ResolveAsync(location, cancellationToken);
    }
}
