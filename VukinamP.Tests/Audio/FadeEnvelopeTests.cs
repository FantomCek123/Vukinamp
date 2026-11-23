using VukinamP.Audio.Dsp;

namespace VukinamP.Tests.Audio;

public sealed class FadeEnvelopeTests
{
    private const int Frames = 100;
    private const float Tolerance = 1e-5f;
    private const int AllocationIterations = 100;

    [Fact]
    public void New_IsAtInitialGainAndSettled()
    {
        var envelope = new FadeEnvelope(0.5f);

        Assert.Equal(0.5f, envelope.Gain);
        Assert.Equal(0.5f, envelope.Target);
        Assert.True(envelope.IsSettled);
        Assert.False(envelope.IsSilent);
    }

    [Fact]
    public void Process_AtFullGain_LeavesSamplesUnchanged()
    {
        var envelope = new FadeEnvelope();
        var samples = Ones(Frames);

        envelope.Process(samples);

        Assert.All(samples, sample => Assert.Equal(1f, sample));
    }

    [Fact]
    public void FadeTo_WithZeroFrames_AppliesAtOnce()
    {
        var envelope = new FadeEnvelope();
        envelope.FadeTo(0.25f, 0);
        var samples = Ones(Frames);

        envelope.Process(samples);

        Assert.All(samples, sample => Assert.Equal(0.25f, sample));
        Assert.True(envelope.IsSettled);
    }

    [Fact]
    public void FadeIn_RisesSmoothlyAndReachesTargetOnLastFrame()
    {
        var envelope = new FadeEnvelope(0f);
        envelope.FadeTo(1f, Frames);
        var samples = Ones(Frames * 2);

        envelope.Process(samples);

        var gains = LeftChannel(samples);
        for (var frame = 1; frame < Frames; frame++)
        {
            Assert.True(gains[frame] > gains[frame - 1]);
        }

        Assert.Equal(1f, gains[Frames - 1]);
        Assert.All(gains[Frames..], gain => Assert.Equal(1f, gain));
        Assert.True(envelope.IsSettled);
        Assert.Equal(1f, envelope.Gain);
    }

    [Fact]
    public void FadeOut_ToZero_EndsSilentAndClearsTheRest()
    {
        var envelope = new FadeEnvelope();
        envelope.FadeTo(0f, Frames);
        var samples = Ones(Frames * 2);

        envelope.Process(samples);

        Assert.Equal(0f, samples[(Frames - 1) * 2]);
        Assert.All(samples[(Frames * 2)..], sample => Assert.Equal(0f, sample));
        Assert.True(envelope.IsSilent);
    }

    [Fact]
    public void FadeInAndFadeOutTogether_KeepConstantPower()
    {
        var fadingOut = new FadeEnvelope(1f);
        var fadingIn = new FadeEnvelope(0f);
        fadingOut.FadeTo(0f, Frames);
        fadingIn.FadeTo(1f, Frames);
        var outSamples = Ones(Frames);
        var inSamples = Ones(Frames);

        fadingOut.Process(outSamples);
        fadingIn.Process(inSamples);

        for (var i = 0; i < outSamples.Length; i++)
        {
            Assert.Equal(1f, (outSamples[i] * outSamples[i]) + (inSamples[i] * inSamples[i]), Tolerance);
        }
    }

    [Fact]
    public void FadeTo_MidFade_ContinuesFromCurrentGainWithoutJump()
    {
        var envelope = new FadeEnvelope();
        envelope.FadeTo(0f, Frames);
        var first = Ones(Frames / 2);
        envelope.Process(first);
        var lastGain = first[^1];

        envelope.FadeTo(1f, Frames);
        var second = Ones(Frames);
        envelope.Process(second);

        Assert.True(Math.Abs(second[0] - lastGain) < 0.05f);
        Assert.Equal(1f, second[^1]);
    }

    [Fact]
    public void IsSettled_IsFalseUntilAudioThreadReachesTarget()
    {
        var envelope = new FadeEnvelope();
        envelope.FadeTo(0f, Frames);

        Assert.False(envelope.IsSettled);
        Assert.False(envelope.IsSilent);

        envelope.Process(Ones(Frames / 2));
        Assert.False(envelope.IsSettled);

        envelope.Process(Ones(Frames / 2));
        Assert.True(envelope.IsSilent);
    }

    [Fact]
    public void IsSilentNow_PicksUpNewRequest()
    {
        var envelope = new FadeEnvelope(0f);
        Assert.True(envelope.IsSilentNow());

        envelope.FadeTo(1f, Frames);

        Assert.False(envelope.IsSilentNow());
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void InvalidGain_Throws(float gain)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FadeEnvelope(gain));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FadeEnvelope().FadeTo(gain, Frames));
    }

    [Fact]
    public void FadeTo_NegativeFrames_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FadeEnvelope().FadeTo(1f, -1));

    [Fact]
    public void Process_DoesNotAllocate()
    {
        var envelope = new FadeEnvelope();
        var samples = Ones(Frames);

        var allocated = Allocations.Measure(
            i =>
            {
                envelope.FadeTo(i % 2 == 0 ? 0f : 1f, Frames / 2);
                envelope.Process(samples);
                _ = envelope.IsSilentNow();
            },
            AllocationIterations,
            AllocationIterations);

        Assert.Equal(0, allocated);
    }

    private static float[] Ones(int frames) => Enumerable.Repeat(1f, frames * 2).ToArray();

    private static float[] LeftChannel(float[] samples) => samples.Where((_, index) => index % 2 == 0).ToArray();
}
