using NAudio.Wave;
using VukinamP.Audio.Formats;

namespace VukinamP.Tests.Audio;

/// <summary>Beskonačan stereo izvor u zajedničkom formatu: svaki uzorak ima istu vrednost (ili do zadatog broja okvira).</summary>
internal sealed class ConstantSampleProvider : ISampleProvider
{
    private long _remainingSamples;

    public ConstantSampleProvider(float value, int sampleRate = MixFormat.DefaultSampleRate, long frames = long.MaxValue / 4)
    {
        Value = value;
        WaveFormat = MixFormat.Create(sampleRate);
        _remainingSamples = frames * MixFormat.Channels;
    }

    public float Value { get; }

    public WaveFormat WaveFormat { get; }

    public int ReadCount { get; private set; }

    public int Read(float[] buffer, int offset, int count)
    {
        ReadCount++;
        var read = (int)Math.Min(count, _remainingSamples);
        buffer.AsSpan(offset, read).Fill(Value);
        _remainingSamples -= read;
        return read;
    }
}
