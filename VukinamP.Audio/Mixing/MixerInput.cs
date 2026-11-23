using NAudio.Wave;
using VukinamP.Audio.Dsp;
using VukinamP.Audio.Formats;

namespace VukinamP.Audio.Mixing;

/// <summary>
/// Jedan ulaz miksera (deck) sa svojim fade-om. Kad izvor dođe do kraja, ili se završi fade do tišine posle
/// <see cref="FadeOutAndFinish"/>, audio nit ga samo obeleži kao gotovog (<see cref="IsFinished"/>);
/// kontroler ga uklanja iz miksera i zove <see cref="Dispose"/>.
/// </summary>
/// <remarks>
/// <para>
/// Ulaz napravljen sa <see cref="CreateSuccessor"/> čeka prethodnika (<see cref="IsWaiting"/>) i kreće sam, na tačnom
/// okviru: <see cref="AudioMixer.CrossfadeFrames"/> pre kraja prethodnika (crossfade), odnosno na okviru posle njegovog
/// poslednjeg (gapless). Početak bira audio nit, a otkazivanje (<see cref="TryCancelStart"/>) bilo koja nit; o tome ko je
/// bio prvi odlučuje jedna atomska promena stanja, pa otkazan ulaz sigurno nikad nije zazvučao.
/// </para>
/// <para>
/// Ulaz ima dva fade-a koji se množe: <see cref="Fade"/> zadaje kontroler (ručni prelaz, seek, stop), a pretapanje
/// između pesama samo audio nit, pa se zahtevi te dve niti nikad ne gaze. Pre njih ide <see cref="TrackGain"/>,
/// pojačanje pesme (normalizacija glasnoće).
/// </para>
/// </remarks>
public sealed class MixerInput : IDisposable
{
    private const int StateActive = 0;
    private const int StateWaiting = 1;
    private const int StateCancelled = 2;
    private const int NoFade = -1;
    private const long NoBlock = -1;

    private readonly ISampleProvider _source;
    private readonly ITrackSampleProvider? _track;
    private readonly FadeEnvelope _transitionFade;
    private volatile bool _isFinished;
    private volatile bool _isRetiring;
    private volatile bool _hasEndedNaturally;
    private volatile MixerInput? _predecessor;
    private int _startState;

    // Samo audio nit: plan prelaza za tekući blok (u uzorcima) i mesto prirodnog kraja.
    private int _blockStart;
    private int _fadeOutAt = NoFade;
    private int _fadeOutFrames;
    private long _endedInBlock = NoBlock;
    private int _endedAt;

    /// <param name="source">
    /// Izvor u zajedničkom formatu; ako je <see cref="IDisposable"/>, ulaz ga zatvara. Ako je
    /// <see cref="ITrackSampleProvider"/>, sledeća pesma posle njega kreće na tačan okvir.
    /// </param>
    /// <param name="initialGain">Pojačanje ručnog fade-a na početku (0 za fade-in).</param>
    /// <param name="trackGain">Pojačanje pesme (normalizacija glasnoće) na početku; 1 ne menja zvuk.</param>
    public MixerInput(ISampleProvider source, float initialGain = 1f, float trackGain = 1f)
        : this(source, initialGain, trackGain, predecessor: null, waiting: false)
    {
    }

    private MixerInput(ISampleProvider source, float initialGain, float trackGain, MixerInput? predecessor, bool waiting)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        _track = source as ITrackSampleProvider;
        _predecessor = predecessor;
        _startState = waiting ? StateWaiting : StateActive;
        Fade = new FadeEnvelope(initialGain);
        TrackGain = new FadeEnvelope(trackGain);

        // Ulaz koji čeka kreće iz tišine; da li ulazi postepeno (crossfade) ili odmah (gapless), bira audio nit.
        _transitionFade = new FadeEnvelope(waiting ? 0f : 1f);
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    public ISampleProvider Source => _source;

    /// <summary>Ručni fade (ručni prelaz, seek, stop); zadaje ga kontroler.</summary>
    public FadeEnvelope Fade { get; }

    /// <summary>
    /// Pojačanje pesme (normalizacija glasnoće), primenjuje se pre fade-ova; zadaje ga engine. Može da bude i veće
    /// od 1: vrhove iznad plafona hvata limiter na kraju lanca.
    /// </summary>
    public FadeEnvelope TrackGain { get; }

    /// <summary>Audio nit ga više ne čita: izvor je gotov ili je utišan posle <see cref="FadeOutAndFinish"/>.</summary>
    public bool IsFinished => _isFinished;

    /// <summary>Ulaz se utišava i završava (zamenjen drugom pesmom, seek, stop), a ne svira do kraja.</summary>
    public bool IsRetiring => _isRetiring;

    /// <summary>
    /// Izvor je odsviran do kraja, a ulaz se u tom trenutku nije sklanjao (<see cref="FadeOutAndFinish"/>).
    /// Kasnije sklanjanje to ne menja.
    /// </summary>
    public bool HasEndedNaturally => _hasEndedNaturally;

    /// <summary>Ulaz čeka prethodnika i još se ne čita.</summary>
    public bool IsWaiting => Volatile.Read(ref _startState) == StateWaiting;

    /// <summary>Ulaz se čita: običan ulaz od početka, a ulaz koji je čekao od trenutka kad je krenuo.</summary>
    public bool HasStarted => Volatile.Read(ref _startState) == StateActive;

    /// <summary>
    /// Ulaz posle koga ovaj kreće; <see langword="null"/> znači "na početku sledećeg bloka". Engine ga menja kad seek
    /// zameni deck prethodne pesme. Bilo koja nit.
    /// </summary>
    public MixerInput? Predecessor
    {
        get => _predecessor;
        set => _predecessor = value;
    }

    /// <summary>
    /// Ulaz koji kreće sam posle <paramref name="predecessor"/>: na početku crossfade-a, odnosno na okviru posle
    /// poslednjeg okvira prethodnika (gapless). Do tada se ne čita, pa mu se izvor (deck) ne troši.
    /// </summary>
    /// <param name="trackGain">Pojačanje pesme (normalizacija glasnoće) na početku.</param>
    public static MixerInput CreateSuccessor(ISampleProvider source, MixerInput? predecessor, float trackGain = 1f) =>
        new(source, initialGain: 1f, trackGain, predecessor, waiting: true);

    /// <summary>
    /// Otkazuje početak ulaza koji čeka. Vraća <see langword="false"/> ako je ulaz već krenuo (ili nije čekao).
    /// Posle uspeha audio nit ga više ne čita, a izvor ostaje otvoren. Bilo koja nit.
    /// </summary>
    public bool TryCancelStart() =>
        Interlocked.CompareExchange(ref _startState, StateCancelled, StateWaiting) == StateWaiting;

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

    /// <summary>
    /// Prva faza bloka (samo audio nit): ulaz koji čeka proverava da li kreće u ovom bloku. Ide pre čitanja svih
    /// ulaza, jer prethodnik mora da počne da se utišava na tačnom okviru, pre nego što se pročita.
    /// </summary>
    internal void PlanStart(int blockFrames, long crossfadeFrames)
    {
        if (Volatile.Read(ref _startState) != StateWaiting)
        {
            return;
        }

        var predecessor = _predecessor;
        int startFrame;
        int fadeFrames;

        if (predecessor is null || predecessor.HasEndedNaturally)
        {
            startFrame = 0;
            fadeFrames = 0;
        }
        else
        {
            // Prethodnik koji se sklanja ne vodi u sledeću pesmu; engine ovaj ulaz otkazuje ili vezuje za nov deck.
            if (predecessor.IsRetiring || predecessor._track?.RemainingFrames is not { } remaining)
            {
                return;
            }

            var overlap = TrackTransitionPlanner.GetOverlapFrames(
                crossfadeFrames,
                predecessor._track.LengthFrames,
                _track?.LengthFrames ?? long.MaxValue);

            if (!TrackTransitionPlanner.TryGetStart(remaining, overlap, blockFrames, out startFrame, out fadeFrames))
            {
                return;
            }
        }

        if (!TryActivate())
        {
            return;
        }

        _blockStart = startFrame * MixFormat.Channels;
        _transitionFade.FadeTo(1f, fadeFrames);

        if (fadeFrames > 0 && predecessor is not null)
        {
            predecessor._fadeOutAt = startFrame * MixFormat.Channels;
            predecessor._fadeOutFrames = fadeFrames;
        }
    }

    /// <summary>
    /// Druga faza bloka (samo audio nit, preko miksera): dodaje ovaj ulaz u <paramref name="output"/>, od okvira na
    /// kome kreće, uz utišavanje od okvira na kome počinje pretapanje.
    /// </summary>
    internal void Mix(Span<float> output, float[] scratch, long block)
    {
        if (_isFinished)
        {
            return;
        }

        var state = Volatile.Read(ref _startState);
        if (state == StateCancelled || (state == StateWaiting && !TryStartAfterPredecessorEnded(block)))
        {
            return;
        }

        var position = Math.Min(_blockStart, output.Length);
        _blockStart = 0;

        if (_fadeOutAt != NoFade)
        {
            var fadeAt = Math.Min(_fadeOutAt, output.Length);
            _fadeOutAt = NoFade;

            if (fadeAt > position && !MixRange(output, scratch, position, fadeAt, block))
            {
                return;
            }

            position = Math.Max(position, fadeAt);
            _transitionFade.FadeTo(0f, _fadeOutFrames);
        }

        MixRange(output, scratch, position, output.Length, block);
    }

    private bool TryActivate() =>
        Interlocked.CompareExchange(ref _startState, StateActive, StateWaiting) == StateWaiting;

    // Prethodnik je završio pre nego što se znao njegov tačan kraj (npr. saznao se tek u ovom bloku):
    // sledeća pesma kreće tačno na okviru posle njegovog poslednjeg.
    private bool TryStartAfterPredecessorEnded(long block)
    {
        var predecessor = _predecessor;
        if (predecessor is not null && !predecessor.HasEndedNaturally)
        {
            return false;
        }

        if (!TryActivate())
        {
            return false;
        }

        _blockStart = predecessor is not null && predecessor._endedInBlock == block ? predecessor._endedAt : 0;
        _transitionFade.FadeTo(1f, 0);
        return true;
    }

    // Vraća false kad izvor dođe do kraja; tada pamti gde je u bloku završio.
    private bool MixRange(Span<float> output, float[] scratch, int from, int to, long block)
    {
        var done = from;
        while (done < to)
        {
            var wanted = Math.Min(scratch.Length, to - done);
            var read = Read(scratch, wanted);

            var target = output.Slice(done, read);
            for (var i = 0; i < read; i++)
            {
                target[i] += scratch[i];
            }

            done += read;
            if (read < wanted)
            {
                _endedInBlock = block;
                _endedAt = done;
                return false;
            }
        }

        return true;
    }

    // Čita i primenjuje pojačanje pesme i oba fade-a. Manje od traženog znači kraj.
    private int Read(float[] buffer, int count)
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

        var read = _source.Read(buffer, 0, count);
        var samples = buffer.AsSpan(0, read);
        TrackGain.Process(samples);
        Fade.Process(samples);
        _transitionFade.Process(samples);

        if (read < count)
        {
            _hasEndedNaturally = !_isRetiring;
            _isFinished = true;
        }

        return read;
    }
}
