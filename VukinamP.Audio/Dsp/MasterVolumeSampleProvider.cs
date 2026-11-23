using NAudio.Wave;
using VukinamP.Audio.Formats;

namespace VukinamP.Audio.Dsp;

/// <summary>
/// Glavna glasnoća. <see cref="Gain"/> se menja sa bilo koje niti; audio nit ga čita jednom po bloku i do njega
/// stiže linearno tokom tog bloka, da pomeranje slajdera ne krcka.
/// </summary>
public sealed class MasterVolumeSampleProvider : ISampleProvider
{
    public const float MinGain = 0f;
    public const float MaxGain = 1f;

    private readonly ISampleProvider _source;

    // Objavljuje bilo koja nit.
    private float _targetGain = MaxGain;

    // Samo audio nit.
    private float _gain = MaxGain;

    public MasterVolumeSampleProvider(ISampleProvider source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    /// <summary>Linearno pojačanje (0 do 1); položaj slajdera se pretvara preko <see cref="VolumeCurve"/>.</summary>
    public float Gain
    {
        get => Volatile.Read(ref _targetGain);
        set
        {
            if (!float.IsFinite(value) || value < MinGain || value > MaxGain)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Pojačanje mora biti između 0 i 1.");
            }

            Volatile.Write(ref _targetGain, value);
        }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        var read = _source.Read(buffer, offset, count);
        var samples = buffer.AsSpan(offset, read);
        var target = Volatile.Read(ref _targetGain);
        var frames = samples.Length / MixFormat.Channels;

        if (target != _gain && frames > 0)
        {
            var step = (target - _gain) / frames;
            for (var frame = 0; frame < frames; frame++)
            {
                var gain = _gain + (step * (frame + 1));
                var index = frame * MixFormat.Channels;
                samples[index] *= gain;
                samples[index + 1] *= gain;
            }

            _gain = target;
            return read;
        }

        if (_gain != MaxGain)
        {
            for (var i = 0; i < samples.Length; i++)
            {
                samples[i] *= _gain;
            }
        }

        return read;
    }
}
