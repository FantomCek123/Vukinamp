using VukinamP.Playback.Sleep;

namespace VukinamP.Tests.Playback;

public sealed class SleepTimerTests
{
    private static readonly TimeSpan Fade = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(60, 1f)]
    [InlineData(10, 1f)]
    [InlineData(5, 0.5f)]
    [InlineData(1, 0.1f)]
    [InlineData(0, 0f)]
    [InlineData(-3, 0f)]
    public void GetGain_FallsLinearlyDuringFade(double remainingSeconds, float expected) =>
        Assert.Equal(expected, SleepFade.GetGain(TimeSpan.FromSeconds(remainingSeconds), Fade), 0.0001f);

    [Fact]
    public void GetGain_WithoutFade_IsFullUntilTheEnd()
    {
        Assert.Equal(1f, SleepFade.GetGain(TimeSpan.FromMilliseconds(1), TimeSpan.Zero));
        Assert.Equal(0f, SleepFade.GetGain(TimeSpan.Zero, TimeSpan.Zero));
    }

    [Fact]
    public void AfterTime_KeepsDurationAndFade()
    {
        var request = SleepTimerRequest.AfterTime(TimeSpan.FromMinutes(30));

        Assert.Equal(SleepTimerMode.AfterTime, request.Mode);
        Assert.Equal(TimeSpan.FromMinutes(30), request.Duration);
        Assert.Equal(SleepTimerRequest.DefaultFadeDuration, request.FadeDuration);
    }

    [Fact]
    public void AfterTime_FadeIsNeverLongerThanTheTimer()
    {
        var request = SleepTimerRequest.AfterTime(SleepTimerRequest.MinDuration, SleepTimerRequest.MaxFadeDuration);

        Assert.Equal(SleepTimerRequest.MinDuration, request.FadeDuration);
    }

    [Fact]
    public void AfterTime_OutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SleepTimerRequest.AfterTime(TimeSpan.FromSeconds(59)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SleepTimerRequest.AfterTime(TimeSpan.FromHours(25)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SleepTimerRequest.AfterTime(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SleepTimerRequest.AfterTime(TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(2)));
    }

    [Fact]
    public void AfterTrack_HasNoDurationOrFade()
    {
        var request = SleepTimerRequest.AfterTrack();

        Assert.Equal(SleepTimerMode.AfterTrack, request.Mode);
        Assert.Equal(TimeSpan.Zero, request.Duration);
        Assert.Equal(TimeSpan.Zero, request.FadeDuration);
    }
}
