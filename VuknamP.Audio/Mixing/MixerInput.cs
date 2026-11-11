using NAudio.Wave;
using VuknamP.Audio.Dsp;

namespace VuknamP.Audio.Mixing;

/// <summary>
/// Jedan ulaz miksera (deck) sa svojim fade-om. Kad izvor dođe do kraja, ili se završi fade do tišine posle
/// <see cref="FadeOutAndFinish"/>, audio nit ga samo obeleži kao gotovog (<see cref="IsFinished"/>);
/// kontroler ga uklanja iz miksera i zove <see cref="Dispose"/>.
/// </summary>
public sealed class MixerInput : IDisposable
{
    private readonly ISampleProvider _source;
    private volatile bool _isFinished;
    private volatile bool _isRetiring;

    /// <param name="source">Izvor u zajedničkom formatu; ako je <see cref="IDisposable"/>, ulaz ga zatvara.</param>
    /// <param name="initialGain">Pojačanje na početku (0 za fade-in).</param>
    public MixerInput(ISampleProvider source, float initialGain = 1f)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        Fade = new FadeEnvelope(initialGain);
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    public ISampleProvider Source => _source;

    public FadeEnvelope Fade { get; }

    /// <summary>Audio nit ga više ne čita: izvor je gotov ili je utišan posle <see cref="FadeOutAndFinish"/>.</summary>
    public bool IsFinished => _isFinished;

    /// <summary>Ulaz se utišava i završava (zamenjen drugom pesmom, seek, stop), a ne svira do kraja.</summary>
    public bool IsRetiring => _isRetiring;

    /// <summary>Utišava ulaz za <paramref name="frames"/> okvira, pa ga završava. Bilo koja nit.</summary>
    public void FadeOutAndFinish(int frames)
    {
        _isRetiring = true;
        Fade.FadeTo(0f, frames);
    }

    public void Dispose()
    {
        if (_source is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    /// <summary>Čita i primenjuje fade (samo audio nit, preko miksera). Manje od traženog znači kraj.</summary>
    internal int Read(float[] buffer, int offset, int count)
    {
        if (_isFinished)
        {
            return 0;
        }

        if (_isRetiring && Fade.IsSilentNow())
        {
            _isFinished = true;
            return 0;
        }

        var read = _source.Read(buffer, offset, count);
        Fade.Process(buffer.AsSpan(offset, read));

        if (read < count)
        {
            _isFinished = true;
        }

        return read;
    }
}
