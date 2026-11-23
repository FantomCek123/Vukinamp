using VukinamP.Audio.Dsp;

namespace VukinamP.Tests.Audio;

/// <summary>Glasnoća, balans, kriva glasnoće i fade pauze na kraju lanca.</summary>
public sealed class MasterChainTests
{
    private const int BlockFrames = 480;
    private const int BlockSamples = BlockFrames * 2;
    private const float Input = 0.8f;
    private const int AllocationIterations = 100;

    [Fact]
    public void Volume_Default_PassesThrough()
    {
        var volume = new MasterVolumeSampleProvider(new ConstantSampleProvider(Input));

        Assert.All(Read(volume), sample => Assert.Equal(Input, sample));
    }

    [Fact]
    public void Volume_Change_RampsOverOneBlockThenHolds()
    {
        var volume = new MasterVolumeSampleProvider(new ConstantSampleProvider(Input));
        Read(volume);

        volume.Gain = 0.5f;
        var ramp = Read(volume);
        var held = Read(volume);

        Assert.True(ramp[0] > Input * 0.5f);
        Assert.True(ramp[0] < Input);
        Assert.Equal(Input * 0.5f, ramp[^1], 1e-6f);
        Assert.All(held, sample => Assert.Equal(Input * 0.5f, sample));
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    public void Volume_OutOfRange_Throws(float gain)
    {
        var volume = new MasterVolumeSampleProvider(new ConstantSampleProvider(Input));

        Assert.Throws<ArgumentOutOfRangeException>(() => volume.Gain = gain);
    }

    [Fact]
    public void Balance_Center_PassesThrough()
    {
        var balance = new BalanceSampleProvider(new ConstantSampleProvider(Input));

        Assert.All(Read(balance), sample => Assert.Equal(Input, sample));
    }

    [Fact]
    public void Balance_FullRight_SilencesLeftAfterRamp()
    {
        var balance = new BalanceSampleProvider(new ConstantSampleProvider(Input));
        balance.Balance = BalanceSampleProvider.MaxBalance;

        var ramp = Read(balance);
        var held = Read(balance);

        Assert.True(ramp[0] > 0f);
        Assert.Equal(0f, ramp[^2], 1e-6f);
        for (var i = 0; i < held.Length; i += 2)
        {
            Assert.Equal(0f, held[i]);
            Assert.Equal(Input, held[i + 1]);
        }
    }

    [Fact]
    public void Balance_HalfLeft_HalvesRight()
    {
        var balance = new BalanceSampleProvider(new ConstantSampleProvider(Input));
        balance.Balance = -0.5f;

        Read(balance);
        var held = Read(balance);

        Assert.Equal(Input, held[0]);
        Assert.Equal(Input * 0.5f, held[1], 1e-6f);
    }

    [Theory]
    [InlineData(-1.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    public void Balance_OutOfRange_Throws(float value)
    {
        var balance = new BalanceSampleProvider(new ConstantSampleProvider(Input));

        Assert.Throws<ArgumentOutOfRangeException>(() => balance.Balance = value);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.5f, 0.125f)]
    [InlineData(1f, 1f)]
    public void VolumeCurve_ToGain_IsCubic(float level, float gain)
    {
        Assert.Equal(gain, VolumeCurve.ToGain(level), 1e-6f);
        Assert.Equal(level, VolumeCurve.ToLevel(gain), 1e-6f);
    }

    [Fact]
    public void VolumeCurve_IsMonotonic()
    {
        var previous = -1f;
        for (var step = 0; step <= 100; step++)
        {
            var gain = VolumeCurve.ToGain(step / 100f);
            Assert.True(gain > previous);
            previous = gain;
        }
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.1f)]
    public void VolumeCurve_OutOfRange_Throws(float level) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => VolumeCurve.ToGain(level));

    [Fact]
    public void Fader_HoldingSilence_StopsReadingSource()
    {
        var source = new ConstantSampleProvider(Input);
        var fader = new FaderSampleProvider(source, holdSourceWhenSilent: true);
        fader.Envelope.FadeTo(0f, BlockFrames);

        Read(fader);
        var readsAfterFade = source.ReadCount;
        var silence = Read(fader);

        Assert.Equal(readsAfterFade, source.ReadCount);
        Assert.All(silence, sample => Assert.Equal(0f, sample));

        fader.Envelope.FadeTo(1f, BlockFrames);
        Read(fader);
        Assert.Equal(readsAfterFade + 1, source.ReadCount);
    }

    [Fact]
    public void Fader_WithoutHold_KeepsReadingWhenSilent()
    {
        var source = new ConstantSampleProvider(Input);
        var fader = new FaderSampleProvider(source, initialGain: 0f);

        Read(fader);

        Assert.Equal(1, source.ReadCount);
    }

    [Fact]
    public void VolumeBalanceAndFader_DoNotAllocate()
    {
        var fader = new FaderSampleProvider(new ConstantSampleProvider(Input), holdSourceWhenSilent: true);
        var volume = new MasterVolumeSampleProvider(fader);
        var balance = new BalanceSampleProvider(volume);
        var buffer = new float[BlockSamples];

        var allocated = Allocations.Measure(
            i =>
            {
                volume.Gain = (i % 10) / 10f;
                balance.Balance = ((i % 5) - 2) / 2f;
                fader.Envelope.FadeTo(i % 3 == 0 ? 0f : 1f, BlockFrames / 2);
                balance.Read(buffer, 0, BlockSamples);
            },
            AllocationIterations,
            AllocationIterations);

        Assert.Equal(0, allocated);
    }

    private static float[] Read(NAudio.Wave.ISampleProvider provider)
    {
        var buffer = new float[BlockSamples];
        Assert.Equal(BlockSamples, provider.Read(buffer, 0, BlockSamples));
        return buffer;
    }
}
