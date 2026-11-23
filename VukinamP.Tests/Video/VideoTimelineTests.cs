using VukinamP.Video.Playback;

namespace VukinamP.Tests.Video;

public sealed class VideoTimelineTests
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(105);

    [Fact]
    public void VideoTime_FollowsHeardSound_ReadPositionMinusOutputLatency() =>
        Assert.Equal(TimeSpan.FromMilliseconds(9895), VideoTimeline.GetVideoTime(TimeSpan.FromSeconds(10), Latency, TimeSpan.Zero));

    [Fact]
    public void PositiveDelay_SoundLaterThanPicture_PictureGoesAhead() =>
        Assert.Equal(TimeSpan.FromMilliseconds(10145), VideoTimeline.GetVideoTime(TimeSpan.FromSeconds(10), Latency, TimeSpan.FromMilliseconds(250)));

    [Fact]
    public void NegativeDelay_SoundEarlier_PictureGoesBack() =>
        Assert.Equal(TimeSpan.FromMilliseconds(9695), VideoTimeline.GetVideoTime(TimeSpan.FromSeconds(10), Latency, TimeSpan.FromMilliseconds(-200)));

    [Fact]
    public void VideoTime_NeverBeforeStart()
    {
        Assert.Equal(TimeSpan.Zero, VideoTimeline.GetVideoTime(TimeSpan.FromMilliseconds(50), Latency, TimeSpan.Zero));
        Assert.Equal(TimeSpan.Zero, VideoTimeline.GetVideoTime(TimeSpan.FromSeconds(1), Latency, TimeSpan.FromSeconds(-5)));
    }

    [Theory]
    [InlineData(0, 50, 1, 50)]
    [InlineData(50, 50, 1, 100)]
    [InlineData(0, 50, -1, -50)]
    [InlineData(-30, 10, -1, -40)]
    [InlineData(4980, 50, 1, 5000)]
    [InlineData(-4990, 500, -1, -5000)]
    [InlineData(1234, 50, 0, 0)]
    public void StepAudioDelay_MovesByStep_WithinLimits(int current, int step, int direction, int expected) =>
        Assert.Equal(expected, VideoTimeline.StepAudioDelay(current, step, direction));

    [Fact]
    public void StepAudioDelay_RejectsZeroStep() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => VideoTimeline.StepAudioDelay(0, 0, 1));
}
