using NAudio.Wave;
using VukinamP.Audio.Formats;

namespace VukinamP.Audio.Dsp;

/// <summary>
/// Limiter sa pogledom unapred na kraju lanca: nijedan uzorak ne prelazi plafon (zbir pesama u prelazu, balans,
/// pojačanje normalizacije), a ispod plafona zvuk prolazi nepromenjen, samo zakašnjen za pogled unapred.
/// </summary>
/// <remarks>
/// <para>
/// Za svaki okvir se računa potrebno pojačanje (plafon / vrh, najviše 1). Najmanje potrebno pojačanje u poslednjih
/// L okvira (klizni minimum), usrednjeno preko istih L okvira, daje glatko utišavanje koje počinje L okvira pre vrha,
/// a zvuk kasni L − 1 okvir. Svaka vrednost u proseku pokriva okvir koji tada izlazi, pa prosek nikad nije veći od
/// pojačanja potrebnog za njega: vrh nikad ne prelazi plafon. Posle vrha se pojačanje vraća eksponencijalno.
/// </para>
/// <para>Radi samo na audio niti; svi nizovi se prave u konstruktoru, pa <see cref="Read"/> ne alocira.</para>
/// </remarks>
public sealed class LimiterSampleProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    private readonly float _ceiling;
    private readonly float _releaseCoefficient;
    private readonly int _lookaheadFrames;

    // Linija kašnjenja: stereo okviri u krug.
    private readonly float[] _delay;

    // Klizni minimum potrebnog pojačanja: monotoni red (vrednosti rastu od početka ka kraju) u krugu.
    private readonly float[] _minimumValues;
    private readonly long[] _minimumFrames;
    private int _minimumHead;
    private int _minimumCount;

    // Prosek kliznog minimuma.
    private readonly float[] _averageWindow;
    private double _averageSum;

    private long _frame;
    private int _position;
    private float _gain = 1f;

    public LimiterSampleProvider(ISampleProvider source, LimiterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (!MixFormat.IsMixFormat(source.WaveFormat))
        {
            throw new ArgumentException("Limiter radi samo u zajedničkom formatu (float, stereo).", nameof(source));
        }

        options ??= LimiterOptions.Default;
        var sampleRate = source.WaveFormat.SampleRate;

        _source = source;
        _ceiling = options.CeilingGain;
        _lookaheadFrames = Math.Max(1, (int)Math.Round(options.Lookahead.TotalSeconds * sampleRate));
        _releaseCoefficient = (float)(1 - Math.Exp(-1 / (options.Release.TotalSeconds * sampleRate)));

        _delay = new float[_lookaheadFrames * MixFormat.Channels];
        _minimumValues = new float[_lookaheadFrames];
        _minimumFrames = new long[_lookaheadFrames];
        _averageWindow = new float[_lookaheadFrames];
        Array.Fill(_averageWindow, 1f);
        _averageSum = _lookaheadFrames;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    /// <summary>Plafon kao linearna vrednost uzorka.</summary>
    public float Ceiling => _ceiling;

    /// <summary>Za koliko okvira limiter kasni (pogled unapred).</summary>
    public int LatencyFrames => _lookaheadFrames - 1;

    public int Read(float[] buffer, int offset, int count)
    {
        var read = _source.Read(buffer, offset, count);
        var samples = buffer.AsSpan(offset, read);
        var frames = samples.Length / MixFormat.Channels;

        for (var frame = 0; frame < frames; frame++)
        {
            var index = frame * MixFormat.Channels;
            var left = samples[index];
            var right = samples[index + 1];

            var peak = Math.Max(Math.Abs(left), Math.Abs(right));
            var required = peak > _ceiling ? _ceiling / peak : 1f;
            var minimum = PushMinimum(required);

            _averageSum += minimum - _averageWindow[_position];
            _averageWindow[_position] = minimum;
            var average = (float)(_averageSum / _lookaheadFrames);

            // Utišavanje odmah (prosek je već gladak), vraćanje postepeno; oba puta pojačanje ostaje ≤ proseka.
            _gain = average < _gain ? average : _gain + ((average - _gain) * _releaseCoefficient);

            // Upis tekućeg okvira, pa čitanje onog koji je ušao L − 1 okvira ranije.
            var delayIndex = _position * MixFormat.Channels;
            _delay[delayIndex] = left;
            _delay[delayIndex + 1] = right;
            _position = (_position + 1) % _lookaheadFrames;

            var outputIndex = _position * MixFormat.Channels;
            samples[index] = Math.Clamp(_delay[outputIndex] * _gain, -_ceiling, _ceiling);
            samples[index + 1] = Math.Clamp(_delay[outputIndex + 1] * _gain, -_ceiling, _ceiling);

            _frame++;
        }

        return read;
    }

    private float PushMinimum(float value)
    {
        // Prvo sa početka ono što izlazi iz prozora od L okvira, pa u redu nikad nema više od L vrednosti.
        while (_minimumCount > 0 && _minimumFrames[_minimumHead] <= _frame - _lookaheadFrames)
        {
            _minimumHead = Wrap(_minimumHead + 1);
            _minimumCount--;
        }

        // Sa kraja se izbacuju vrednosti koje nikad više neće biti minimum.
        while (_minimumCount > 0 && _minimumValues[Wrap(_minimumHead + _minimumCount - 1)] >= value)
        {
            _minimumCount--;
        }

        var tail = Wrap(_minimumHead + _minimumCount);
        _minimumValues[tail] = value;
        _minimumFrames[tail] = _frame;
        _minimumCount++;

        return _minimumValues[_minimumHead];
    }

    private int Wrap(int index) => index % _lookaheadFrames;
}
