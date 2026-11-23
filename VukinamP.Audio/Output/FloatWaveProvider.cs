using System.Runtime.InteropServices;
using NAudio.Wave;

namespace VukinamP.Audio.Output;

/// <summary>
/// Predaje float uzorke audio izlazu kao bajtove, bez alokacija. NAudio-ov <c>SampleToWaveProvider</c> pravi nov
/// objekat pri svakom čitanju, a audio nit ne sme da alocira.
/// </summary>
public sealed class FloatWaveProvider : IWaveProvider
{
    // Pomoćni bafer; veći zahtev izlaza se puni u više komada.
    private const int ScratchSamples = 16_384;

    private readonly ISampleProvider _source;
    private readonly float[] _scratch = new float[ScratchSamples];

    /// <param name="source">Izvor u IEEE float formatu.</param>
    public FloatWaveProvider(ISampleProvider source)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (source.WaveFormat.Encoding != WaveFormatEncoding.IeeeFloat)
        {
            throw new ArgumentException("Izvor mora biti u IEEE float formatu.", nameof(source));
        }

        _source = source;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    public int Read(byte[] buffer, int offset, int count)
    {
        var destination = buffer.AsSpan(offset, count);
        var samples = count / sizeof(float);
        var done = 0;

        while (done < samples)
        {
            var wanted = Math.Min(_scratch.Length, samples - done);
            var read = _source.Read(_scratch, 0, wanted);

            MemoryMarshal.AsBytes(_scratch.AsSpan(0, read)).CopyTo(destination[(done * sizeof(float))..]);
            done += read;

            if (read < wanted)
            {
                break;
            }
        }

        return done * sizeof(float);
    }
}
