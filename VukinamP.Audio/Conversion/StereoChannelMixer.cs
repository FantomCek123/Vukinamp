using NAudio.Wave;
using VukinamP.Audio.Formats;

namespace VukinamP.Audio.Conversion;

/// <summary>
/// Pretvara izvor sa bilo kojim brojem kanala u stereo: mono se udvaja, višekanalni zvuk (npr. 5.1 iz MP4) se miksuje.
/// </summary>
/// <remarks>
/// <para>
/// Media Foundation ne prijavljuje raspored zvučnika, pa se pretpostavlja standardni Windows redosled za dati broj
/// kanala (FL, FR, FC, LFE, zadnji, bočni). Centar i surround ulaze sa −3 dB, LFE se izostavlja.
/// Za više od 8 kanala uzima se samo prednji par.
/// </para>
/// <para>
/// Koeficijenti se skaliraju tako da zbir po izlaznom kanalu ne pređe 1, pa miks ne može da pređe pun opseg
/// (kasniji gain normalizacije nadoknađuje tišu glasnoću). Radi na dekoder niti; bafer izvora raste samo po potrebi.
/// </para>
/// </remarks>
public sealed class StereoChannelMixer : ISampleProvider
{
    private const float MinusThreeDecibels = 0.70710678f;
    private const float MinusSixDecibels = 0.5f;
    private const int MaxKnownLayoutChannels = 8;

    private static readonly (float Left, float Right) FrontLeft = (1f, 0f);
    private static readonly (float Left, float Right) FrontRight = (0f, 1f);
    private static readonly (float Left, float Right) Center = (MinusThreeDecibels, MinusThreeDecibels);
    private static readonly (float Left, float Right) LowFrequency = (0f, 0f);
    private static readonly (float Left, float Right) SurroundLeft = (MinusThreeDecibels, 0f);
    private static readonly (float Left, float Right) SurroundRight = (0f, MinusThreeDecibels);
    private static readonly (float Left, float Right) BackCenter = (MinusSixDecibels, MinusSixDecibels);
    private static readonly (float Left, float Right) Mono = (1f, 1f);
    private static readonly (float Left, float Right) Ignored = (0f, 0f);

    private readonly ISampleProvider _source;
    private readonly int _sourceChannels;
    private readonly float[] _leftGains;
    private readonly float[] _rightGains;
    private float[] _sourceBuffer = [];

    public StereoChannelMixer(ISampleProvider source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        _sourceChannels = source.WaveFormat.Channels;
        (_leftGains, _rightGains) = CreateGains(_sourceChannels);
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, MixFormat.Channels);
    }

    public WaveFormat WaveFormat { get; }

    public int Read(float[] buffer, int offset, int count)
    {
        var frames = count / MixFormat.Channels;
        var sourceCount = frames * _sourceChannels;

        if (_sourceBuffer.Length < sourceCount)
        {
            _sourceBuffer = new float[sourceCount];
        }

        var framesRead = _source.Read(_sourceBuffer, 0, sourceCount) / _sourceChannels;
        var output = buffer.AsSpan(offset, framesRead * MixFormat.Channels);

        for (var frame = 0; frame < framesRead; frame++)
        {
            var input = _sourceBuffer.AsSpan(frame * _sourceChannels, _sourceChannels);
            var left = 0f;
            var right = 0f;

            for (var channel = 0; channel < input.Length; channel++)
            {
                left += input[channel] * _leftGains[channel];
                right += input[channel] * _rightGains[channel];
            }

            output[frame * MixFormat.Channels] = left;
            output[(frame * MixFormat.Channels) + 1] = right;
        }

        return output.Length;
    }

    private static (float[] Left, float[] Right) CreateGains(int channels)
    {
        var layout = GetLayout(channels);
        var left = layout.Select(gain => gain.Left).ToArray();
        var right = layout.Select(gain => gain.Right).ToArray();

        // Zbir po izlazu najviše 1: miks pun opseg ulaza ne može da pređe pun opseg izlaza.
        var scale = 1f / Math.Max(1f, Math.Max(left.Sum(), right.Sum()));
        for (var channel = 0; channel < channels; channel++)
        {
            left[channel] *= scale;
            right[channel] *= scale;
        }

        return (left, right);
    }

    private static (float Left, float Right)[] GetLayout(int channels) => channels switch
    {
        1 => [Mono],
        2 => [FrontLeft, FrontRight],
        3 => [FrontLeft, FrontRight, Center],
        4 => [FrontLeft, FrontRight, SurroundLeft, SurroundRight],
        5 => [FrontLeft, FrontRight, Center, SurroundLeft, SurroundRight],
        6 => [FrontLeft, FrontRight, Center, LowFrequency, SurroundLeft, SurroundRight],
        7 => [FrontLeft, FrontRight, Center, LowFrequency, BackCenter, SurroundLeft, SurroundRight],
        MaxKnownLayoutChannels =>
            [FrontLeft, FrontRight, Center, LowFrequency, SurroundLeft, SurroundRight, SurroundLeft, SurroundRight],
        _ => [FrontLeft, FrontRight, .. Enumerable.Repeat(Ignored, channels - 2)],
    };
}
