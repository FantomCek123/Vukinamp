using NAudio.Wave;
using VukinamP.Audio.Formats;

namespace VukinamP.Audio.Dsp;

/// <summary>
/// Balans levo–desno, kao na pojačalu: u sredini oba kanala su na punoj jačini, a pomeranje na jednu stranu
/// linearno utišava suprotan kanal (na kraju potpuno). <see cref="Balance"/> se menja sa bilo koje niti, a promena
/// se raspoređuje na ceo blok, da ne krcka.
/// </summary>
public sealed class BalanceSampleProvider : ISampleProvider
{
    public const float MinBalance = -1f;
    public const float Center = 0f;
    public const float MaxBalance = 1f;

    private readonly ISampleProvider _source;

    // Objavljuje bilo koja nit.
    private float _balance = Center;

    // Samo audio nit.
    private float _leftGain = 1f;
    private float _rightGain = 1f;

    public BalanceSampleProvider(ISampleProvider source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    /// <summary>−1 je samo levi kanal, 0 sredina, 1 samo desni kanal.</summary>
    public float Balance
    {
        get => Volatile.Read(ref _balance);
        set
        {
            if (!float.IsFinite(value) || value < MinBalance || value > MaxBalance)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Balans mora biti između −1 i 1.");
            }

            Volatile.Write(ref _balance, value);
        }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        var read = _source.Read(buffer, offset, count);
        var samples = buffer.AsSpan(offset, read);
        var balance = Volatile.Read(ref _balance);
        var leftTarget = balance > Center ? 1f - balance : 1f;
        var rightTarget = balance < Center ? 1f + balance : 1f;
        var frames = samples.Length / MixFormat.Channels;

        if (frames == 0)
        {
            return read;
        }

        if (leftTarget == _leftGain && rightTarget == _rightGain)
        {
            if (_leftGain != 1f || _rightGain != 1f)
            {
                for (var frame = 0; frame < frames; frame++)
                {
                    var index = frame * MixFormat.Channels;
                    samples[index] *= _leftGain;
                    samples[index + 1] *= _rightGain;
                }
            }

            return read;
        }

        var leftStep = (leftTarget - _leftGain) / frames;
        var rightStep = (rightTarget - _rightGain) / frames;
        for (var frame = 0; frame < frames; frame++)
        {
            var index = frame * MixFormat.Channels;
            samples[index] *= _leftGain + (leftStep * (frame + 1));
            samples[index + 1] *= _rightGain + (rightStep * (frame + 1));
        }

        _leftGain = leftTarget;
        _rightGain = rightTarget;
        return read;
    }
}
