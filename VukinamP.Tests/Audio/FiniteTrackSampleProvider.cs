using NAudio.Wave;
using VukinamP.Audio.Formats;
using VukinamP.Audio.Mixing;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Stereo pesma u zajedničkom formatu sa istom vrednošću svakog uzorka i zadatim brojem okvira. Kraj se zna od početka
/// (kao deck kad je dekodovanje gotovo), osim ako <see cref="IsEndKnown"/> nije isključeno.
/// </summary>
internal sealed class FiniteTrackSampleProvider : ITrackSampleProvider
{
    private long _remainingFrames;

    public FiniteTrackSampleProvider(float value, long frames, bool endKnown = true, int sampleRate = MixFormat.DefaultSampleRate)
    {
        Value = value;
        LengthFrames = frames;
        IsEndKnown = endKnown;
        WaveFormat = MixFormat.Create(sampleRate);
        _remainingFrames = frames;
    }

    public float Value { get; }

    public WaveFormat WaveFormat { get; }

    public bool IsEndKnown { get; set; }

    public long? RemainingFrames => IsEndKnown ? _remainingFrames : null;

    public long LengthFrames { get; }

    public int ReadCount { get; private set; }

    public int Read(float[] buffer, int offset, int count)
    {
        ReadCount++;
        var frames = (int)Math.Min(count / MixFormat.Channels, _remainingFrames);
        var samples = frames * MixFormat.Channels;
        buffer.AsSpan(offset, samples).Fill(Value);
        _remainingFrames -= frames;
        return samples;
    }
}
