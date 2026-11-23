using VukinamP.Playback.Transitions;

namespace VukinamP.Tests.Playback;

public sealed class TransitionCurveOptionsTests
{
    [Fact]
    public void Default_HasDefaultSharpness()
    {
        Assert.Equal(TransitionCurveOptions.DefaultSharpness, TransitionCurveOptions.Default.Sharpness);
        Assert.Equal(TransitionCurveOptions.DefaultSharpness, new TransitionCurveOptions().Sharpness);
    }

    [Theory]
    [InlineData(TransitionCurveOptions.MinSharpness)]
    [InlineData(TransitionCurveOptions.MaxSharpness)]
    [InlineData(73)]
    public void Sharpness_InRange_IsAccepted(int sharpness)
    {
        var options = TransitionCurveOptions.Default with { Sharpness = sharpness };

        Assert.Equal(sharpness, options.Sharpness);
    }

    [Theory]
    [InlineData(TransitionCurveOptions.MinSharpness - 1)]
    [InlineData(TransitionCurveOptions.MaxSharpness + 1)]
    public void Sharpness_OutOfRange_Throws(int sharpness)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TransitionCurveOptions { Sharpness = sharpness });
    }

    [Fact]
    public void Options_WithSameValues_AreEqual()
    {
        Assert.Equal(new TransitionCurveOptions { Sharpness = 20 }, TransitionCurveOptions.Default with { Sharpness = 20 });
        Assert.NotEqual(new TransitionCurveOptions { Sharpness = 20 }, TransitionCurveOptions.Default);
    }
}
