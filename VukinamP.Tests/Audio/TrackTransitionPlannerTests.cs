using VukinamP.Audio.Mixing;

namespace VukinamP.Tests.Audio;

public sealed class TrackTransitionPlannerTests
{
    private const int BlockFrames = 480;

    [Fact]
    public void Overlap_IsCrossfadeForLongTracks() =>
        Assert.Equal(4_800, TrackTransitionPlanner.GetOverlapFrames(4_800, 1_000_000, 2_000_000));

    [Fact]
    public void Overlap_IsAtMostHalfOfShorterTrack()
    {
        Assert.Equal(300, TrackTransitionPlanner.GetOverlapFrames(4_800, 1_000, 600));
        Assert.Equal(500, TrackTransitionPlanner.GetOverlapFrames(4_800, 1_000, 1_000_000));
    }

    [Fact]
    public void Overlap_WithoutCrossfade_IsGapless()
    {
        Assert.Equal(0, TrackTransitionPlanner.GetOverlapFrames(0, 1_000_000, 1_000_000));
        Assert.Equal(0, TrackTransitionPlanner.GetOverlapFrames(4_800, 1, 1_000_000));
    }

    [Fact]
    public void Start_AfterThisBlock_IsNotPlanned()
    {
        Assert.False(TrackTransitionPlanner.TryGetStart(remainingFrames: 2_000, overlapFrames: 960, BlockFrames, out _, out _));
        Assert.False(TrackTransitionPlanner.TryGetStart(remainingFrames: BlockFrames, overlapFrames: 0, BlockFrames, out _, out _));
    }

    [Fact]
    public void Start_InThisBlock_IsOverlapBeforeEnd()
    {
        Assert.True(TrackTransitionPlanner.TryGetStart(remainingFrames: 1_000, overlapFrames: 960, BlockFrames, out var start, out var fade));

        Assert.Equal(40, start);
        Assert.Equal(960, fade);
    }

    [Fact]
    public void Start_Late_IsAtOnceAndFadesOverRemainder()
    {
        Assert.True(TrackTransitionPlanner.TryGetStart(remainingFrames: 700, overlapFrames: 960, BlockFrames, out var start, out var fade));

        Assert.Equal(0, start);
        Assert.Equal(700, fade);
    }

    [Fact]
    public void Start_Gapless_IsFrameAfterLastFrameWithoutFade()
    {
        Assert.True(TrackTransitionPlanner.TryGetStart(remainingFrames: 123, overlapFrames: 0, BlockFrames, out var start, out var fade));

        Assert.Equal(123, start);
        Assert.Equal(0, fade);
    }

    [Fact]
    public void Start_NothingLeft_IsAtOnce()
    {
        Assert.True(TrackTransitionPlanner.TryGetStart(remainingFrames: 0, overlapFrames: 960, BlockFrames, out var start, out var fade));

        Assert.Equal(0, start);
        Assert.Equal(0, fade);
    }

    [Fact]
    public void Start_NegativeArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TrackTransitionPlanner.TryGetStart(-1, 0, BlockFrames, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => TrackTransitionPlanner.TryGetStart(0, -1, BlockFrames, out _, out _));
    }
}
