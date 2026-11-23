using NAudio.Wave;

namespace VukinamP.Tests.Audio;

/// <summary>Izvor uzoraka iz niza (kanali naizmenično), za testove konverzije.</summary>
internal sealed class ArraySampleProvider : ISampleProvider
{
    private readonly float[] _samples;
    private int _position;

    public ArraySampleProvider(float[] samples, int sampleRate, int channels)
    {
        _samples = samples;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
    }

    public WaveFormat WaveFormat { get; }

    /// <summary>Sinus iste frekvencije u svim kanalima.</summary>
    public static ArraySampleProvider Sine(int sampleRate, int channels, int frames, double frequency, double amplitude)
    {
        var samples = new float[frames * channels];
        for (var frame = 0; frame < frames; frame++)
        {
            var value = (float)(amplitude * Math.Sin(2 * Math.PI * frequency * frame / sampleRate));
            samples.AsSpan(frame * channels, channels).Fill(value);
        }

        return new ArraySampleProvider(samples, sampleRate, channels);
    }

    public int Read(float[] buffer, int offset, int count)
    {
        var read = Math.Min(count, _samples.Length - _position);
        _samples.AsSpan(_position, read).CopyTo(buffer.AsSpan(offset, read));
        _position += read;
        return read;
    }

    /// <summary>Čita sve do kraja, u komadima zadate veličine.</summary>
    public static float[] ReadAll(ISampleProvider provider, int chunk)
    {
        var result = new List<float>();
        var buffer = new float[chunk];

        int read;
        while ((read = provider.Read(buffer, 0, chunk)) > 0)
        {
            result.AddRange(buffer.AsSpan(0, read));
        }

        return [.. result];
    }
}
