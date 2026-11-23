using System.Runtime.InteropServices;
using VukinamP.Audio.Output;

namespace VukinamP.Tests.Audio;

public sealed class FloatWaveProviderTests
{
    private const int SampleRate = 48_000;
    private const int AllocationIterations = 100;

    [Fact]
    public void Read_CopiesFloatsAsBytes()
    {
        var samples = Enumerable.Range(0, 100).Select(i => i / 100f).ToArray();
        var provider = new FloatWaveProvider(new ArraySampleProvider(samples, SampleRate, 2));
        var bytes = new byte[samples.Length * sizeof(float)];

        Assert.Equal(bytes.Length, provider.Read(bytes, 0, bytes.Length));
        Assert.Equal(samples, MemoryMarshal.Cast<byte, float>(bytes).ToArray());
    }

    [Fact]
    public void Read_RequestLargerThanScratch_FillsEverything()
    {
        var samples = Enumerable.Range(0, 50_000).Select(i => (float)i).ToArray();
        var provider = new FloatWaveProvider(new ArraySampleProvider(samples, SampleRate, 2));
        var bytes = new byte[(samples.Length * sizeof(float)) + 3];

        Assert.Equal(samples.Length * sizeof(float), provider.Read(bytes, 3, samples.Length * sizeof(float)));
        Assert.Equal(samples, MemoryMarshal.Cast<byte, float>(bytes.AsSpan(3)).ToArray());
    }

    [Fact]
    public void Read_SourceEnds_ReturnsOnlyWhatWasRead()
    {
        var provider = new FloatWaveProvider(new ArraySampleProvider([1f, 2f], SampleRate, 2));

        Assert.Equal(2 * sizeof(float), provider.Read(new byte[64], 0, 64));
    }

    [Fact]
    public void Constructor_NonFloatSource_Throws()
    {
        var pcm = new PcmFormatProvider(new ConstantSampleProvider(0f));

        Assert.Throws<ArgumentException>(() => new FloatWaveProvider(pcm));
    }

    [Fact]
    public void Read_DoesNotAllocate()
    {
        var provider = new FloatWaveProvider(new ConstantSampleProvider(0.5f));
        var bytes = new byte[38_400];

        var allocated = Allocations.Measure(_ => provider.Read(bytes, 0, bytes.Length), AllocationIterations, AllocationIterations);

        Assert.Equal(0, allocated);
    }

    /// <summary>Izvor koji prijavljuje 16-bitni PCM format.</summary>
    private sealed class PcmFormatProvider(NAudio.Wave.ISampleProvider inner) : NAudio.Wave.ISampleProvider
    {
        public NAudio.Wave.WaveFormat WaveFormat { get; } = new(SampleRate, 16, 2);

        public int Read(float[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
    }
}
