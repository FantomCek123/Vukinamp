using VukinamP.Playback.Ordering;

namespace VukinamP.Tests.Playback;

public sealed class TrackOrderOptionsTests
{
    private const int ExpectedDefaultAntiRepeatCount = 10;

    [Fact]
    public void Default_AntiRepeatIsTen()
    {
        Assert.Equal(ExpectedDefaultAntiRepeatCount, TrackOrderOptions.Default.AntiRepeatCount);
        Assert.Equal(ExpectedDefaultAntiRepeatCount, new TrackOrderOptions().AntiRepeatCount);
    }

    [Fact]
    public void MaxAntiRepeat_MatchesRecentTracksCapacity()
    {
        Assert.Equal(RecentTracks.Capacity, TrackOrderOptions.MaxAntiRepeatCount);
    }

    [Theory]
    [InlineData(TrackOrderOptions.MinAntiRepeatCount)]
    [InlineData(TrackOrderOptions.MaxAntiRepeatCount)]
    [InlineData(25)]
    public void AntiRepeat_InRange_IsAccepted(int count)
    {
        Assert.Equal(count, new TrackOrderOptions { AntiRepeatCount = count }.AntiRepeatCount);
    }

    [Theory]
    [InlineData(TrackOrderOptions.MinAntiRepeatCount - 1)]
    [InlineData(TrackOrderOptions.MaxAntiRepeatCount + 1)]
    public void AntiRepeat_OutOfRange_Throws(int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrackOrderOptions { AntiRepeatCount = count });
    }
}
