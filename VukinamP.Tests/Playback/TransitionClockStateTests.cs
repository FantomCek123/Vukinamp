using VukinamP.Playback.Transitions;

namespace VukinamP.Tests.Playback;

public sealed class TransitionClockStateTests
{
    [Fact]
    public void Initial_IsZeroAndNotPaused()
    {
        Assert.Equal(TimeSpan.Zero, TransitionClockState.Initial.Elapsed);
        Assert.False(TransitionClockState.Initial.IsPaused);
        Assert.Equal(new TransitionClockState(), TransitionClockState.Initial);
    }

    [Fact]
    public void NegativeElapsed_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TransitionClockState { Elapsed = TimeSpan.FromTicks(-1) });
    }

    [Fact]
    public void SameValues_AreEqual()
    {
        var a = new TransitionClockState { Elapsed = TimeSpan.FromMinutes(3), IsPaused = true };
        var b = new TransitionClockState { Elapsed = TimeSpan.FromMinutes(3), IsPaused = true };

        Assert.Equal(a, b);
    }
}
