using Microsoft.Extensions.Time.Testing;
using VukinamP.Playback.Transitions;

namespace VukinamP.Tests.Playback;

public sealed class TransitionClockTests
{
    private const int ThreePlaylists = 3;

    private static readonly TimeSpan Hour = TimeSpan.FromMinutes(60);

    private readonly FakeTimeProvider _time = new();

    private static TimeSpan Minutes(double value) => TimeSpan.FromMinutes(value);

    private TransitionClock NewClock() => new(_time);

    private TransitionClock PlayingClock()
    {
        var clock = NewClock();
        clock.SetPlaybackActive(true);
        return clock;
    }

    [Fact]
    public void NewClock_StartsAtZero_NotPausedAndNotRunning()
    {
        var clock = NewClock();

        Assert.Equal(TimeSpan.Zero, clock.Elapsed);
        Assert.False(clock.IsPaused);
        Assert.False(clock.IsPlaybackActive);
        Assert.False(clock.IsRunning);
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new TransitionClock(null!));
        Assert.Throws<ArgumentNullException>(() => new TransitionClock(_time, null!));
    }

    [Fact]
    public void WithoutPlayback_TimeDoesNotCount()
    {
        var clock = NewClock();

        _time.Advance(Minutes(10));

        Assert.Equal(TimeSpan.Zero, clock.Elapsed);
    }

    [Fact]
    public void WhilePlaying_CountsElapsedTime()
    {
        var clock = PlayingClock();

        _time.Advance(Minutes(5));

        Assert.True(clock.IsRunning);
        Assert.Equal(Minutes(5), clock.Elapsed);
    }

    [Fact]
    public void PlaybackPause_StopsClock_AndResumeContinues()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(3));

        clock.SetPlaybackActive(false);
        _time.Advance(Minutes(20));
        Assert.Equal(Minutes(3), clock.Elapsed);

        clock.SetPlaybackActive(true);
        _time.Advance(Minutes(2));
        Assert.Equal(Minutes(5), clock.Elapsed);
    }

    [Fact]
    public void RepeatedPlaybackActive_DoesNotLoseOrDoubleCountTime()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(4));

        clock.SetPlaybackActive(true);
        _time.Advance(Minutes(1));
        clock.SetPlaybackActive(false);
        clock.SetPlaybackActive(false);
        _time.Advance(Minutes(7));

        Assert.Equal(Minutes(5), clock.Elapsed);
    }

    [Fact]
    public void ManyStartsAndStops_SumOnlyPlayingIntervals()
    {
        var clock = NewClock();
        var expected = TimeSpan.Zero;

        for (var i = 1; i <= 50; i++)
        {
            clock.SetPlaybackActive(true);
            var playing = TimeSpan.FromSeconds(i);
            _time.Advance(playing);
            expected += playing;

            clock.SetPlaybackActive(false);
            _time.Advance(TimeSpan.FromSeconds(i * 3));
        }

        Assert.Equal(expected, clock.Elapsed);
    }

    [Fact]
    public void ManualPause_StopsClockWhileMusicPlays()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(10));

        clock.Pause();
        _time.Advance(Minutes(30));

        Assert.True(clock.IsPaused);
        Assert.True(clock.IsPlaybackActive);
        Assert.False(clock.IsRunning);
        Assert.Equal(Minutes(10), clock.Elapsed);
    }

    [Fact]
    public void ManualResume_ContinuesFromPausedValue()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(10));
        clock.Pause();
        _time.Advance(Minutes(30));

        clock.Resume();
        _time.Advance(Minutes(5));

        Assert.False(clock.IsPaused);
        Assert.Equal(Minutes(15), clock.Elapsed);
    }

    [Fact]
    public void ManualPause_StaysInEffectWhenPlaybackStarts()
    {
        var clock = NewClock();
        clock.Pause();

        clock.SetPlaybackActive(true);
        _time.Advance(Minutes(8));

        Assert.False(clock.IsRunning);
        Assert.Equal(TimeSpan.Zero, clock.Elapsed);
    }

    [Fact]
    public void SetPaused_TogglesPause()
    {
        var clock = NewClock();

        clock.SetPaused(true);
        Assert.True(clock.IsPaused);

        clock.SetPaused(false);
        Assert.False(clock.IsPaused);
    }

    [Fact]
    public void Reset_WhileRunning_CountsFromZero()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(25));

        clock.Reset();
        _time.Advance(Minutes(2));

        Assert.Equal(Minutes(2), clock.Elapsed);
    }

    [Fact]
    public void Reset_KeepsManualPause()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(25));
        clock.Pause();

        clock.Reset();
        _time.Advance(Minutes(2));

        Assert.True(clock.IsPaused);
        Assert.Equal(TimeSpan.Zero, clock.Elapsed);
    }

    [Fact]
    public void SetElapsed_WhileRunning_ContinuesFromNewValue()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(5));

        clock.SetElapsed(Minutes(40));
        _time.Advance(Minutes(3));

        Assert.Equal(Minutes(43), clock.Elapsed);
    }

    [Fact]
    public void SetElapsed_WhileStopped_HoldsValue()
    {
        var clock = NewClock();

        clock.SetElapsed(Minutes(12));
        _time.Advance(Minutes(3));

        Assert.Equal(Minutes(12), clock.Elapsed);
    }

    [Fact]
    public void SetElapsed_BeyondDuration_IsAllowed()
    {
        var clock = NewClock();

        clock.SetElapsed(Hour * 3);

        Assert.Equal(Hour * 3, clock.Elapsed);
    }

    [Fact]
    public void SetElapsed_Negative_ThrowsAndKeepsValue()
    {
        var clock = NewClock();
        clock.SetElapsed(Minutes(7));

        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetElapsed(TimeSpan.FromTicks(-1)));
        Assert.Equal(Minutes(7), clock.Elapsed);
    }

    [Fact]
    public void ClockKeepsCountingPastDuration()
    {
        var clock = PlayingClock();

        _time.Advance(Hour + Minutes(30));

        Assert.Equal(Hour + Minutes(30), clock.Elapsed);
    }

    [Fact]
    public void GetState_ReflectsElapsedAndPause()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(17));
        clock.Pause();

        var state = clock.GetState();

        Assert.Equal(Minutes(17), state.Elapsed);
        Assert.True(state.IsPaused);
    }

    [Fact]
    public void GetState_WhileRunning_IncludesCurrentInterval()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(9));

        Assert.Equal(Minutes(9), clock.GetState().Elapsed);
    }

    [Fact]
    public void ConstructedFromState_ContinuesWhereItStopped_OnlyAfterPlaybackStarts()
    {
        var state = new TransitionClockState { Elapsed = Minutes(23) };
        var clock = new TransitionClock(_time, state);

        // Program je upravo pokrenut: muzika još ne svira, pa sat stoji.
        _time.Advance(Minutes(10));
        Assert.Equal(Minutes(23), clock.Elapsed);
        Assert.False(clock.IsPaused);

        clock.SetPlaybackActive(true);
        _time.Advance(Minutes(1));
        Assert.Equal(Minutes(24), clock.Elapsed);
    }

    [Fact]
    public void ConstructedFromPausedState_StaysPaused()
    {
        var clock = new TransitionClock(_time, new TransitionClockState { Elapsed = Minutes(5), IsPaused = true });

        clock.SetPlaybackActive(true);
        _time.Advance(Minutes(10));

        Assert.True(clock.IsPaused);
        Assert.Equal(Minutes(5), clock.Elapsed);
    }

    [Fact]
    public void StateRoundTrip_PreservesClock()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(31));
        clock.Pause();

        var restored = new TransitionClock(_time, clock.GetState());

        Assert.Equal(clock.Elapsed, restored.Elapsed);
        Assert.Equal(clock.IsPaused, restored.IsPaused);
    }

    [Fact]
    public void Restore_WhileRunning_ContinuesFromRestoredValue_AndKeepsPlaybackFlag()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(50));

        clock.Restore(new TransitionClockState { Elapsed = Minutes(10) });
        _time.Advance(Minutes(2));

        Assert.True(clock.IsPlaybackActive);
        Assert.Equal(Minutes(12), clock.Elapsed);
    }

    [Fact]
    public void Restore_PausedState_StopsClock()
    {
        var clock = PlayingClock();

        clock.Restore(new TransitionClockState { Elapsed = Minutes(10), IsPaused = true });
        _time.Advance(Minutes(2));

        Assert.False(clock.IsRunning);
        Assert.Equal(Minutes(10), clock.Elapsed);
    }

    [Fact]
    public void Restore_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => NewClock().Restore(null!));
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(14, 30)]
    [InlineData(15, 30)]
    [InlineData(16, 60)]
    [InlineData(30, 60)]
    [InlineData(44, 60)]
    public void SkipToNextPlaylist_JumpsToPeakOfNextPlaylist(double fromMinutes, double expectedMinutes)
    {
        var clock = NewClock();
        clock.SetElapsed(Minutes(fromMinutes));

        var skipped = clock.SkipToNextPlaylist(TransitionSchedule.Default, ThreePlaylists);

        Assert.True(skipped);
        Assert.Equal(Minutes(expectedMinutes), clock.Elapsed);
    }

    [Theory]
    [InlineData(46)]
    [InlineData(60)]
    [InlineData(120)]
    public void SkipToNextPlaylist_OnLastPlaylist_DoesNothing(double fromMinutes)
    {
        var clock = NewClock();
        clock.SetElapsed(Minutes(fromMinutes));

        var skipped = clock.SkipToNextPlaylist(TransitionSchedule.Default, ThreePlaylists);

        Assert.False(skipped);
        Assert.Equal(Minutes(fromMinutes), clock.Elapsed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SkipToNextPlaylist_WithFewerThanTwoPlaylists_DoesNothing(int playlistCount)
    {
        var clock = NewClock();

        Assert.False(clock.SkipToNextPlaylist(TransitionSchedule.Default, playlistCount));
        Assert.Equal(TimeSpan.Zero, clock.Elapsed);
    }

    [Fact]
    public void SkipToNextPlaylist_WhileRunning_ContinuesFromPeak()
    {
        var clock = PlayingClock();
        _time.Advance(Minutes(5));

        clock.SkipToNextPlaylist(TransitionSchedule.Default, ThreePlaylists);
        _time.Advance(Minutes(1));

        Assert.Equal(Minutes(31), clock.Elapsed);
    }

    [Fact]
    public void SkipToNextPlaylist_WhilePaused_MovesClockAndStaysPaused()
    {
        var clock = PlayingClock();
        clock.Pause();

        clock.SkipToNextPlaylist(TransitionSchedule.Default, ThreePlaylists);
        _time.Advance(Minutes(4));

        Assert.True(clock.IsPaused);
        Assert.Equal(Minutes(30), clock.Elapsed);
    }

    [Fact]
    public void SkipToNextPlaylist_InvalidArguments_Throw()
    {
        var clock = NewClock();

        Assert.Throws<ArgumentNullException>(() => clock.SkipToNextPlaylist(null!, ThreePlaylists));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SkipToNextPlaylist(TransitionSchedule.Default, -1));
    }
}
