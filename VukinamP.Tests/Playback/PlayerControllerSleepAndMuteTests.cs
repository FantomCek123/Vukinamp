using VukinamP.Playback.Player;
using VukinamP.Playback.Session;
using VukinamP.Playback.Sleep;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

/// <summary>Mute i sleep timer u kontroleru (korak 30).</summary>
public sealed partial class PlayerControllerTests
{
    private static readonly TimeSpan SleepDuration = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan SleepFade = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task SetMuted_SilencesEngine_AndKeepsVolume()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        fixture.Controller.SetVolume(0.6f);

        fixture.Controller.SetMuted(true);
        await fixture.SettleAsync();

        Assert.Equal(0f, fixture.Engine.Volume);
        Assert.True(fixture.Controller.Snapshot.IsMuted);
        Assert.Equal(0.6f, fixture.Controller.Snapshot.Volume);

        fixture.Controller.SetMuted(false);
        await fixture.SettleAsync();

        Assert.Equal(0.6f, fixture.Engine.Volume);
        Assert.False(fixture.Controller.Snapshot.IsMuted);
    }

    [Fact]
    public async Task SetVolume_WhileMuted_TurnsMuteOff()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        fixture.Controller.SetMuted(true);

        fixture.Controller.SetVolume(0.3f);
        await fixture.SettleAsync();

        Assert.False(fixture.Controller.Snapshot.IsMuted);
        Assert.Equal(0.3f, fixture.Engine.Volume);
    }

    [Fact]
    public async Task Muted_IsRestoredFromSession_AndSaved()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3), PlaybackSessionState.Initial with { Muted = true, Volume = 0.5f });

        Assert.Equal(0f, fixture.Engine.Volume);
        Assert.True(fixture.Controller.Snapshot.IsMuted);
        Assert.True(fixture.Controller.GetSessionState().Muted);
        Assert.Equal(0.5f, fixture.Controller.GetSessionState().Volume);
    }

    [Fact]
    public async Task SleepTimer_AfterTime_ShowsRemainingTime()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();

        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTime(SleepDuration, SleepFade));
        await fixture.SettleAsync();
        fixture.Time.Advance(TimeSpan.FromSeconds(20));

        var timer = fixture.Controller.Snapshot.SleepTimer;
        Assert.NotNull(timer);
        Assert.Equal(SleepTimerMode.AfterTime, timer.Mode);
        Assert.Equal(TimeSpan.FromSeconds(40), timer.Remaining);
        Assert.False(timer.IsFadingOut);
    }

    [Fact]
    public async Task SleepTimer_AfterTime_FadesOutThenPauses()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        var elapsed = new List<SleepTimerMode>();
        fixture.Controller.SleepTimerElapsed += (_, e) => elapsed.Add(e.Mode);
        await fixture.PlayAsync();

        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTime(SleepDuration, SleepFade));
        await fixture.SettleAsync();

        await AdvanceAsync(fixture, TimeSpan.FromSeconds(49));
        Assert.Equal(1f, fixture.Engine.Volume);

        await AdvanceAsync(fixture, TimeSpan.FromSeconds(6));
        Assert.Equal(0.5f, fixture.Engine.Volume, 0.01f);
        Assert.True(fixture.Controller.Snapshot.SleepTimer!.IsFadingOut);
        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);

        await AdvanceAsync(fixture, TimeSpan.FromSeconds(6));

        Assert.Equal(PlayerStatus.Paused, fixture.Controller.Snapshot.Status);
        Assert.Equal(1, fixture.Engine.PauseCount);
        Assert.Null(fixture.Controller.Snapshot.SleepTimer);
        Assert.Equal([SleepTimerMode.AfterTime], elapsed);

        // Utišan zvuk ostaje utišan dok se ne nastavi; slajder se ne menja.
        Assert.Equal(0f, fixture.Engine.Volume);
        Assert.Equal(1f, fixture.Controller.Snapshot.Volume);
        Assert.False(fixture.Controller.Snapshot.Transition.IsRunning);
    }

    [Fact]
    public async Task SleepTimer_AfterPause_PlayRestoresVolume()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTime(SleepDuration, SleepFade));
        await fixture.SettleAsync();
        await AdvanceAsync(fixture, SleepDuration + TimeSpan.FromSeconds(1));

        await fixture.PlayAsync();

        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);
        Assert.Equal(1f, fixture.Engine.Volume);
    }

    [Fact]
    public async Task SleepTimer_AfterPause_NewTrackPlaysAtFullVolume()
    {
        var playlist = PlaylistOf("p", 3);
        await using var fixture = new Fixture(playlist);
        await fixture.PlayAsync();
        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTime(SleepDuration, SleepFade));
        await fixture.SettleAsync();
        await AdvanceAsync(fixture, SleepDuration + TimeSpan.FromSeconds(1));

        fixture.Controller.PlayTrack(playlist.Tracks[2], playlist.Id);
        await fixture.SettleAsync();

        Assert.Equal("p3", fixture.PlayingTitle);
        Assert.Equal(1f, fixture.Engine.Volume);
    }

    [Fact]
    public async Task SleepTimer_CancelDuringFade_RestoresVolume()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTime(SleepDuration, SleepFade));
        await fixture.SettleAsync();
        await AdvanceAsync(fixture, TimeSpan.FromSeconds(55));

        fixture.Controller.CancelSleepTimer();
        await fixture.SettleAsync();
        await AdvanceAsync(fixture, TimeSpan.FromSeconds(10));

        Assert.Equal(1f, fixture.Engine.Volume);
        Assert.Null(fixture.Controller.Snapshot.SleepTimer);
        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);
        Assert.Equal(0, fixture.Engine.PauseCount);
    }

    [Fact]
    public async Task SleepTimer_NewTimer_ReplacesOld()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTime(SleepDuration, SleepFade));
        await fixture.SettleAsync();

        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTime(TimeSpan.FromMinutes(5), SleepFade));
        await fixture.SettleAsync();
        await AdvanceAsync(fixture, SleepDuration + TimeSpan.FromSeconds(1));

        Assert.Equal(PlayerStatus.Playing, fixture.Controller.Snapshot.Status);
        Assert.Equal(1f, fixture.Engine.Volume);
        Assert.Equal(TimeSpan.FromMinutes(5) - SleepDuration - TimeSpan.FromSeconds(1), fixture.Controller.Snapshot.SleepTimer!.Remaining);
    }

    [Fact]
    public async Task SleepTimer_WhileMuted_StaysSilentAndUnmutesToVolume()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Controller.SetMuted(true);
        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTime(SleepDuration, SleepFade));
        await fixture.SettleAsync();

        await AdvanceAsync(fixture, TimeSpan.FromSeconds(55));
        Assert.Equal(0f, fixture.Engine.Volume);

        fixture.Controller.SetMuted(false);
        await fixture.SettleAsync();
        Assert.Equal(0.5f, fixture.Engine.Volume, 0.01f);
    }

    [Fact]
    public async Task SleepTimer_AfterTime_WhenStopped_OnlyRaisesEvent()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        var raised = 0;
        fixture.Controller.SleepTimerElapsed += (_, _) => raised++;

        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTime(SleepDuration, SleepFade));
        await fixture.SettleAsync();
        await AdvanceAsync(fixture, SleepDuration + TimeSpan.FromSeconds(1));

        Assert.Equal(1, raised);
        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);
        Assert.Equal(0, fixture.Engine.PauseCount);
        Assert.Equal(1f, fixture.Engine.Volume);
    }

    [Fact]
    public async Task SleepTimer_AfterTrack_StopsWhenTrackEnds_AndPlayContinuesWithNext()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        var elapsed = new List<SleepTimerMode>();
        fixture.Controller.SleepTimerElapsed += (_, e) => elapsed.Add(e.Mode);
        await fixture.PlayAsync();

        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTrack());
        await fixture.SettleAsync();
        Assert.Equal(new SleepTimerSnapshot(SleepTimerMode.AfterTrack, null, false), fixture.Controller.Snapshot.SleepTimer);

        // Blizu kraja se sledeća ne učitava (pesma svira do kraja, bez pretapanja).
        var prepared = fixture.Engine.Prepared.Count;
        fixture.Engine.Current!.Position = NearEnd;
        await fixture.TickAsync();
        Assert.Equal(prepared, fixture.Engine.Prepared.Count);

        var played = fixture.Engine.Played.Count;
        await fixture.EndCurrentAsync();

        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);
        Assert.Equal(played, fixture.Engine.Played.Count);
        Assert.Null(fixture.Controller.Snapshot.SleepTimer);
        Assert.Equal([SleepTimerMode.AfterTrack], elapsed);
        Assert.False(fixture.Controller.Snapshot.Transition.IsRunning);

        await fixture.PlayAsync();
        Assert.Equal("p2", fixture.PlayingTitle);
    }

    [Fact]
    public async Task SleepTimer_AfterTrack_DropsPreloadedNextTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        await fixture.PreloadAsync();
        Assert.NotNull(fixture.Engine.Scheduled);

        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTrack());
        await fixture.SettleAsync();

        Assert.Null(fixture.Engine.Scheduled);
        await fixture.EndCurrentAsync();
        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);
    }

    [Fact]
    public async Task SleepTimer_AfterTrack_Cancelled_PlaybackContinues()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTrack());
        fixture.Controller.CancelSleepTimer();
        await fixture.SettleAsync();

        await fixture.EndCurrentAsync();

        Assert.Equal("p2", fixture.PlayingTitle);
        Assert.Null(fixture.Controller.Snapshot.SleepTimer);
    }

    [Fact]
    public async Task SleepTimer_AfterTrack_NextByUser_StopsAfterThatTrack()
    {
        await using var fixture = new Fixture(PlaylistOf("p", 3));
        await fixture.PlayAsync();
        fixture.Controller.StartSleepTimer(SleepTimerRequest.AfterTrack());

        fixture.Controller.Next();
        await fixture.SettleAsync();
        Assert.Equal("p2", fixture.PlayingTitle);

        await fixture.EndCurrentAsync();
        Assert.Equal(PlayerStatus.Stopped, fixture.Controller.Snapshot.Status);
    }

    // Lažno vreme se pomera u koracima tajmera utišavanja, kao što bi teklo, a kontroler obradi svaki korak.
    private static async Task AdvanceAsync(Fixture fixture, TimeSpan duration)
    {
        var step = PlayerController.SleepFadeStepInterval;
        for (var advanced = TimeSpan.Zero; advanced < duration; advanced += step)
        {
            fixture.Time.Advance(step);
        }

        await fixture.SettleAsync();
    }
}
