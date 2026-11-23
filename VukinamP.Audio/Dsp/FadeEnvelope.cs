using VukinamP.Audio.Formats;

namespace VukinamP.Audio.Dsp;

/// <summary>
/// Glatka promena pojačanja (fade) jednog stereo toka. Zahtev zadaje nit kontrolera (<see cref="FadeTo"/>),
/// a primenjuje ga audio nit (<see cref="Process"/>), bez zaključavanja i alokacija.
/// </summary>
/// <remarks>
/// <para>
/// Oblik je equal-power: pojačavanje ide po sinusu, utišavanje po kosinusu, pa zbir snaga dve pesme koje se
/// istovremeno pojačavaju i utišavaju ostaje stalan i glasnoća ne propada u sredini prelaza.
/// </para>
/// <para>
/// Zahtev (cilj i trajanje) se objavljuje kao jedan 64-bitni broj, pa ga audio nit uvek vidi celog. Novi zahtev
/// usred fade-a kreće od trenutnog pojačanja, bez skoka. Od dva zahteva između dva bloka važi poslednji.
/// </para>
/// </remarks>
public sealed class FadeEnvelope
{
    private const float HalfPi = MathF.PI / 2;

    // Objavljuje nit kontrolera.
    private long _request;

    // Objavljuje audio nit.
    private long _settledRequest;
    private float _publishedGain;

    // Samo audio nit.
    private long _appliedRequest;
    private float _gain;
    private float _startGain;
    private float _targetGain;
    private int _rampFrames;
    private int _rampPosition;
    private bool _isRamping;

    /// <param name="initialGain">Pojačanje na početku (0 = tišina, 1 = puna jačina).</param>
    public FadeEnvelope(float initialGain = 1f)
    {
        ValidateGain(initialGain);

        _gain = initialGain;
        _publishedGain = initialGain;
        _request = Pack(initialGain, 0);
        _appliedRequest = _request;
        _settledRequest = _request;
    }

    /// <summary>Cilj poslednjeg zahteva.</summary>
    public float Target => UnpackTarget(Volatile.Read(ref _request));

    /// <summary>Pojačanje posle poslednjeg obrađenog bloka (snimak za prikaz i testove).</summary>
    public float Gain => Volatile.Read(ref _publishedGain);

    /// <summary>Audio nit je stigla do cilja poslednjeg zahteva.</summary>
    public bool IsSettled => Volatile.Read(ref _settledRequest) == Volatile.Read(ref _request);

    /// <summary>Fade do tišine je završen.</summary>
    public bool IsSilent => IsSettled && Target == 0f;

    /// <summary>Menja pojačanje do <paramref name="target"/> za <paramref name="frames"/> okvira (0 = odmah). Bilo koja nit.</summary>
    public void FadeTo(float target, int frames)
    {
        ValidateGain(target);
        ArgumentOutOfRangeException.ThrowIfNegative(frames);

        Volatile.Write(ref _request, Pack(target, frames));
    }

    /// <summary>Da li je tok trenutno potpuno utišan, posle preuzimanja novog zahteva (samo audio nit).</summary>
    public bool IsSilentNow()
    {
        ApplyRequest();
        return !_isRamping && _gain == 0f;
    }

    /// <summary>Primenjuje pojačanje na stereo uzorke, kanali naizmenično (samo audio nit).</summary>
    public void Process(Span<float> samples)
    {
        ApplyRequest();

        var frames = samples.Length / MixFormat.Channels;
        var frame = 0;

        for (; _isRamping && frame < frames; frame++)
        {
            _rampPosition++;
            var isLast = _rampPosition >= _rampFrames;

            // Poslednji okvir uzima tačan cilj: cos(π/2) u float-u nije tačno 0, a tišina mora biti tišina.
            _gain = isLast ? _targetGain : RampGain((float)_rampPosition / _rampFrames);

            var index = frame * MixFormat.Channels;
            samples[index] *= _gain;
            samples[index + 1] *= _gain;

            if (isLast)
            {
                _isRamping = false;
                Volatile.Write(ref _settledRequest, _appliedRequest);
            }
        }

        var rest = samples[(frame * MixFormat.Channels)..];
        if (_gain == 0f)
        {
            rest.Clear();
        }
        else if (_gain != 1f)
        {
            for (var i = 0; i < rest.Length; i++)
            {
                rest[i] *= _gain;
            }
        }

        Volatile.Write(ref _publishedGain, _gain);
    }

    private float RampGain(float progress) => _targetGain > _startGain
        ? _startGain + ((_targetGain - _startGain) * MathF.Sin(progress * HalfPi))
        : _targetGain + ((_startGain - _targetGain) * MathF.Cos(progress * HalfPi));

    private static void ValidateGain(float gain)
    {
        if (!float.IsFinite(gain) || gain < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(gain), gain, "Pojačanje mora biti konačan nenegativan broj.");
        }
    }

    private static long Pack(float target, int frames) =>
        ((long)BitConverter.SingleToInt32Bits(target) << 32) | (uint)frames;

    private static float UnpackTarget(long request) => BitConverter.Int32BitsToSingle((int)(request >> 32));

    private static int UnpackFrames(long request) => (int)(uint)request;

    private void ApplyRequest()
    {
        var request = Volatile.Read(ref _request);
        if (request == _appliedRequest)
        {
            return;
        }

        _appliedRequest = request;
        var target = UnpackTarget(request);
        var frames = UnpackFrames(request);

        if (frames == 0 || target == _gain)
        {
            _gain = target;
            _isRamping = false;
            Volatile.Write(ref _settledRequest, request);
            return;
        }

        _startGain = _gain;
        _targetGain = target;
        _rampFrames = frames;
        _rampPosition = 0;
        _isRamping = true;
    }
}
