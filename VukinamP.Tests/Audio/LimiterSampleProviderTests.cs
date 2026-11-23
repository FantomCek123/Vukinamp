using VukinamP.Audio.Dsp;

namespace VukinamP.Tests.Audio;

public sealed class LimiterSampleProviderTests
{
    private const int SampleRate = 48_000;
    private const int BlockSamples = 960;
    private const int AllocationIterations = 100;

    // 5 ms na 48 kHz, minus jedan okvir.
    private const int ExpectedLatencyFrames = 239;

    private static readonly float Ceiling = LimiterOptions.Default.CeilingGain;

    [Fact]
    public void Constructor_NonMixFormat_Throws()
    {
        var mono = new ArraySampleProvider([0f], SampleRate, 1);

        Assert.Throws<ArgumentException>(() => new LimiterSampleProvider(mono));
    }

    [Fact]
    public void LatencyFrames_IsLookaheadMinusOne()
    {
        var limiter = new LimiterSampleProvider(new ConstantSampleProvider(0f));

        Assert.Equal(ExpectedLatencyFrames, limiter.LatencyFrames);
        Assert.Equal(Ceiling, limiter.Ceiling);
    }

    [Fact]
    public void Read_BelowCeiling_PassesUnchangedButDelayed()
    {
        var input = Signal(SampleRate, frame => 0.5f * MathF.Sin(frame * 0.01f));
        var limiter = new LimiterSampleProvider(new ArraySampleProvider(input, SampleRate, 2));

        var output = ArraySampleProvider.ReadAll(limiter, BlockSamples);

        for (var frame = 0; frame < ExpectedLatencyFrames; frame++)
        {
            Assert.Equal(0f, output[frame * 2]);
        }

        for (var frame = ExpectedLatencyFrames; frame < SampleRate; frame++)
        {
            Assert.Equal(input[(frame - ExpectedLatencyFrames) * 2], output[frame * 2]);
            Assert.Equal(input[((frame - ExpectedLatencyFrames) * 2) + 1], output[(frame * 2) + 1]);
        }
    }

    [Fact]
    public void Read_LoudSine_NeverExceedsCeiling()
    {
        var input = Signal(SampleRate, frame => 2f * MathF.Sin(frame * 0.05f));
        var limiter = new LimiterSampleProvider(new ArraySampleProvider(input, SampleRate, 2));

        var output = ArraySampleProvider.ReadAll(limiter, BlockSamples);

        Assert.All(output, sample => Assert.InRange(sample, -Ceiling, Ceiling));
        Assert.True(output.Max() > Ceiling * 0.9f);
    }

    [Fact]
    public void Read_SingleSpike_StartsReducingBeforeItAndHitsCeilingExactly()
    {
        const int SpikeFrame = 10_000;
        const float Level = 0.5f;
        const float Spike = 3f;
        var input = Signal(SampleRate / 2, frame => frame == SpikeFrame ? Spike : Level);
        var limiter = new LimiterSampleProvider(new ArraySampleProvider(input, SampleRate, 2));

        var output = ArraySampleProvider.ReadAll(limiter, BlockSamples);
        var spikeOutput = SpikeFrame + ExpectedLatencyFrames;

        Assert.Equal(Ceiling, output[spikeOutput * 2], 1e-4f);
        Assert.True(output[(spikeOutput - 1) * 2] < Level);
        Assert.Equal(Level, output[(spikeOutput - ExpectedLatencyFrames - 2) * 2]);
    }

    [Fact]
    public void Read_AfterLoudBurst_GainRecovers()
    {
        const int BurstFrames = SampleRate / 10;
        const float Quiet = 0.5f;
        var input = Signal(SampleRate * 2, frame => frame < BurstFrames ? 4f : Quiet);
        var limiter = new LimiterSampleProvider(new ArraySampleProvider(input, SampleRate, 2));

        var output = ArraySampleProvider.ReadAll(limiter, BlockSamples);

        Assert.True(output[(BurstFrames + ExpectedLatencyFrames + 10) * 2] < Quiet);
        Assert.Equal(Quiet, output[^2], 0.005f);
    }

    [Fact]
    public void Read_DoesNotAllocate()
    {
        var limiter = new LimiterSampleProvider(new ConstantSampleProvider(2f));
        var buffer = new float[BlockSamples];

        var allocated = Allocations.Measure(_ => limiter.Read(buffer, 0, BlockSamples), AllocationIterations, AllocationIterations);

        Assert.Equal(0, allocated);
    }

    [Fact]
    public void Options_OutOfRange_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LimiterOptions { CeilingDecibels = 0.1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new LimiterOptions { Lookahead = TimeSpan.FromMilliseconds(50) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new LimiterOptions { Release = TimeSpan.FromMilliseconds(1) });
    }

    private static float[] Signal(int frames, Func<int, float> value)
    {
        var samples = new float[frames * 2];
        for (var frame = 0; frame < frames; frame++)
        {
            samples[frame * 2] = value(frame);
            samples[(frame * 2) + 1] = value(frame);
        }

        return samples;
    }
}
