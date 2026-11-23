using VukinamP.Playback.Failures;

namespace VukinamP.Tests.Playback;

public sealed class TrackFailureStreakTests
{
    private const int ExpectedDefaultLimit = 5;

    private static TrackFailureStreak Failures(int count) =>
        Enumerable.Range(0, count).Aggregate(TrackFailureStreak.None, (streak, _) => streak.RecordFailure());

    private static TrackFailureOptions Limit(int count) => new() { PauseAfterConsecutiveFailures = count };

    [Fact]
    public void Default_PausesAfterFiveFailures()
    {
        Assert.Equal(ExpectedDefaultLimit, TrackFailureOptions.Default.PauseAfterConsecutiveFailures);
        Assert.True(TrackFailureOptions.Default.IsPauseEnabled);
    }

    [Theory]
    [InlineData(TrackFailureOptions.MinConsecutiveFailures)]
    [InlineData(TrackFailureOptions.MaxConsecutiveFailures)]
    [InlineData(12)]
    public void Limit_InRange_IsAccepted(int count)
    {
        Assert.Equal(count, Limit(count).PauseAfterConsecutiveFailures);
    }

    [Theory]
    [InlineData(TrackFailureOptions.MinConsecutiveFailures - 1)]
    [InlineData(TrackFailureOptions.MaxConsecutiveFailures + 1)]
    public void Limit_OutOfRange_Throws(int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Limit(count));
    }

    [Fact]
    public void Disabled_TurnsRuleOff()
    {
        var options = Limit(TrackFailureOptions.Disabled);

        Assert.False(options.IsPauseEnabled);
        Assert.False(Failures(1000).ShouldPause(options));
    }

    [Fact]
    public void None_HasZeroFailures()
    {
        Assert.Equal(0, TrackFailureStreak.None.Count);
        Assert.False(TrackFailureStreak.None.ShouldPause(Limit(1)));
    }

    [Fact]
    public void RecordFailure_CountsUp()
    {
        Assert.Equal(3, Failures(3).Count);
    }

    [Fact]
    public void ShouldPause_OnlyFromLimitOn()
    {
        var options = Limit(5);

        Assert.False(Failures(4).ShouldPause(options));
        Assert.True(Failures(5).ShouldPause(options));
        Assert.True(Failures(6).ShouldPause(options));
    }

    [Fact]
    public void RecordSuccess_ResetsStreak()
    {
        var streak = Failures(4).RecordSuccess();

        Assert.Equal(TrackFailureStreak.None, streak);
        Assert.False(streak.RecordFailure().ShouldPause(Limit(5)));
    }

    [Fact]
    public void ShouldPause_NullOptions_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => TrackFailureStreak.None.ShouldPause(null!));
    }
}
