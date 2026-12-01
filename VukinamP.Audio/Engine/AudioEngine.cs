using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Audio.Decks;
using VukinamP.Audio.Decoding;
using VukinamP.Audio.Dsp;
using VukinamP.Audio.Formats;
using VukinamP.Audio.Mixing;
using VukinamP.Audio.Output;
using VukinamP.Audio.Visualization;
using VukinamP.Core.Engine;
using VukinamP.Core.Media;

namespace VukinamP.Audio.Engine;

/// <summary>
/// Audio engine: deck-ovi u mikseru, pa pauza (fade), glasnoća, balans i limiter, pa jedan audio izlaz koji se
/// otvara jednom i sam se oporavlja kad se uređaj promeni.
/// </summary>
/// <remarks>
/// <para>
/// Lanac: mikser → fade pauze → vizuelizacija (samo kopira zvuk) → glasnoća → balans → limiter → izlaz. Frekvencija miksera je frekvencija uređaja pri
/// pokretanju i ne menja se dok program radi; ako nov uređaj radi u drugoj, WASAPI konvertuje.
/// </para>
/// <para>
/// Ručna promena pesme, seek i stop imaju kratak fade (<see cref="AudioEngineOptions.ManualFadeDuration"/>).
/// Seek pravi nov deck na ciljnoj poziciji i kratko ga pretapa sa starim, pa deck ne mora da zna za premotavanje.
/// </para>
/// <para>
/// Sledeća pesma se zakazuje unapred (<see cref="ScheduleNext"/>) i kreće sama na tačnom okviru: na početku crossfade-a
/// (<see cref="CrossfadeDuration"/> pre kraja trenutne) ili, uz nulu, posle poslednjeg okvira trenutne (gapless). Trenutak
/// bira audio nit u mikseru; engine posle toga zakazanu pesmu proglasi trenutnom i javi <see cref="TrackStarted"/>.
/// </para>
/// <para>
/// Svaka pesma ima svoje pojačanje (<see cref="SetTrackGain"/>, normalizacija glasnoće), koje se primenjuje pre
/// fade-ova i ostaje i posle seek-a. Dok se pesma čuje, menja se glatko (<see cref="AudioEngineOptions.TrackGainRampDuration"/>).
/// </para>
/// <para>
/// Metode su bezbedne sa bilo koje niti (kontroler ih zove sa svoje). Audio nit ne uzima bravu i ne diže događaje:
/// samo obeleži gotove i započete ulaze, a tajmer održavanja (na <see cref="MaintenanceInterval"/>) ih sklanja,
/// javlja <see cref="TrackStarted"/> i <see cref="TrackEnded"/> i pauzira izlaz kad ništa ne svira.
/// </para>
/// </remarks>
public sealed partial class AudioEngine : IPlaybackEngine, IDisposable
{
    /// <summary>Koliko često engine sklanja gotove deck-ove i proverava da li izlaz može da se pauzira.</summary>
    public static readonly TimeSpan MaintenanceInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>Najmanje pojačanje pesme (normalizacija) koje engine prihvata, u dB.</summary>
    public const double MinTrackGainDecibels = -60;

    /// <summary>Najveće pojačanje pesme (normalizacija) koje engine prihvata, u dB.</summary>
    public const double MaxTrackGainDecibels = 30;

    /// <summary>Koliko traje promena pojačanja pesme koje prati slajder glasnoće (dovoljno kratko da se ne čuje kašnjenje).</summary>
    public static readonly TimeSpan ImmediateGainRamp = TimeSpan.FromMilliseconds(15);

    /// <summary>Koliko zvuka pokazuje osciloskop (talasni oblik) u jednoj sličici.</summary>
    public static readonly TimeSpan WaveformWindow = TimeSpan.FromMilliseconds(20);

    // Rezerva bafera vizuelizacije preko kašnjenja i prozora, da upis ne stigne do dela koji se čita.
    private static readonly TimeSpan VisualizationBufferMargin = TimeSpan.FromMilliseconds(250);

    private readonly AudioEngineOptions _options;
    private readonly AudioMixer _mixer;
    private readonly FaderSampleProvider _pauseFader;
    private readonly MasterVolumeSampleProvider _volume;
    private readonly BalanceSampleProvider _balance;
    private readonly AudioOutputManager _output;
    private readonly IDisposable? _ownedFactory;
    private readonly ITimer _maintenanceTimer;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private readonly HashSet<EngineTrack> _tracks = [];
    private readonly int _manualFadeFrames;
    private readonly int _pauseFadeFrames;
    private readonly int _trackGainRampFrames;
    private readonly int _immediateGainRampFrames;
    private readonly VisualizationTap _visualizationTap;
    private readonly SpectrumAnalyzer _spectrumAnalyzer;
    private readonly float[] _visualizationSamples;
    private readonly int _visualizationDelayFrames;
    private readonly int _waveformFrames;
    private readonly Lock _visualizationGate = new();

    private EngineTrack? _current;
    private EngineTrack? _scheduled;
    private List<EngineTrack>? _startedTracks;
    private AudioEngineState _state = AudioEngineState.Stopped;
    private CancellationTokenSource? _seekCancellation;
    private long _seekVersion;
    private TimeSpan _crossfadeDuration;
    private float _volumeLevel = VolumeCurve.MaxLevel;
    private long _removedUnderrunCount;
    private volatile bool _isDisposed;

    /// <summary>Engine na podrazumevanom Windows uređaju.</summary>
    public AudioEngine(AudioEngineOptions? options = null, ILoggerFactory? loggerFactory = null)
        : this(new WasapiOutputFactory(), TimeProvider.System, options, loggerFactory, ownsFactory: true)
    {
    }

    /// <param name="outputFactory">Pravi audio izlaz i javlja promene uređaja (u testovima lažni).</param>
    /// <param name="timeProvider">Za tajmere održavanja i oporavka izlaza (u testovima lažni).</param>
    /// <param name="options">Fade-ovi, deck-ovi i limiter.</param>
    /// <param name="loggerFactory">Log za otkaze uređaja i greške pesama.</param>
    public AudioEngine(
        IAudioOutputFactory outputFactory,
        TimeProvider timeProvider,
        AudioEngineOptions? options = null,
        ILoggerFactory? loggerFactory = null)
        : this(outputFactory, timeProvider, options, loggerFactory, ownsFactory: false)
    {
    }

    private AudioEngine(
        IAudioOutputFactory outputFactory,
        TimeProvider timeProvider,
        AudioEngineOptions? options,
        ILoggerFactory? loggerFactory,
        bool ownsFactory)
    {
        ArgumentNullException.ThrowIfNull(outputFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        loggerFactory ??= NullLoggerFactory.Instance;
        _options = options ?? AudioEngineOptions.Default;
        _logger = loggerFactory.CreateLogger<AudioEngine>();
        _ownedFactory = ownsFactory ? outputFactory as IDisposable : null;

        SampleRate = Math.Clamp(
            outputFactory.GetDeviceSampleRate(_options.OutputDeviceId) ?? MixFormat.DefaultSampleRate,
            MixFormat.MinSampleRate,
            MixFormat.MaxSampleRate);
        _manualFadeFrames = ToFrames(_options.ManualFadeDuration);
        _pauseFadeFrames = ToFrames(_options.PauseFadeDuration);
        _trackGainRampFrames = ToFrames(_options.TrackGainRampDuration);
        _immediateGainRampFrames = ToFrames(ImmediateGainRamp);

        // Limiter zvuk zadržava za svoj pogled unapred, a izlaz za svoj bafer.
        OutputLatency = outputFactory.OutputLatency + _options.Limiter.Lookahead;

        // Vizuelizacija vidi zvuk pre glasnoće (kao u Winampu, ne zavisi od slajdera), a posle pauze (u pauzi miruje).
        _visualizationDelayFrames = ToFrames(OutputLatency);
        _waveformFrames = Math.Max(1, ToFrames(WaveformWindow));
        _visualizationSamples = new float[Math.Max(SpectrumAnalyzer.FftSize, _waveformFrames)];
        _spectrumAnalyzer = new SpectrumAnalyzer(SampleRate);

        _mixer = new AudioMixer(SampleRate);
        _pauseFader = new FaderSampleProvider(_mixer, initialGain: 1f, holdSourceWhenSilent: true);
        _visualizationTap = new VisualizationTap(
            _pauseFader,
            _visualizationDelayFrames + _visualizationSamples.Length + ToFrames(VisualizationBufferMargin));
        _volume = new MasterVolumeSampleProvider(_visualizationTap);
        _balance = new BalanceSampleProvider(_volume);
        var limiter = new LimiterSampleProvider(_balance, _options.Limiter);

        _output = new AudioOutputManager(
            new FloatWaveProvider(limiter),
            outputFactory,
            timeProvider,
            loggerFactory.CreateLogger<AudioOutputManager>(),
            _options.OutputDeviceId);

        _maintenanceTimer = timeProvider.CreateTimer(_ => Maintain(), null, MaintenanceInterval, MaintenanceInterval);
    }

    /// <summary>
    /// Trenutna pesma je odsvirana do kraja, a zakazana nije krenula; <see cref="EngineTrackEndedEventArgs.Track"/> je
    /// <see cref="EngineTrack"/>. Stiže sa niti tajmera održavanja.
    /// </summary>
    public event EventHandler<EngineTrackEndedEventArgs>? TrackEnded;

    /// <summary>
    /// Zakazana pesma je krenula sama i sada je trenutna; <see cref="EngineTrackStartedEventArgs.Track"/> je
    /// <see cref="EngineTrack"/>. Stiže sa niti tajmera održavanja.
    /// </summary>
    public event EventHandler<EngineTrackStartedEventArgs>? TrackStarted;

    /// <summary>Frekvencija miksera (uređaja pri pokretanju).</summary>
    public int SampleRate { get; }

    /// <summary>
    /// Koliko pročitan zvuk (<see cref="EngineTrack.Position"/>) kasni dok se ne čuje: bafer izlaza plus pogled unapred
    /// limitera. Slika videa se pomera za toliko unazad, da prati zvuk koji se čuje.
    /// </summary>
    public TimeSpan OutputLatency { get; }

    public AudioEngineState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    /// <summary>Pesma koja svira ili je pauzirana; <see langword="null"/> kad engine stoji.</summary>
    /// <remarks>Zakazana pesma koja je upravo krenula je već trenutna, i pre nego što stigne <see cref="TrackStarted"/>.</remarks>
    public EngineTrack? CurrentTrack
    {
        get
        {
            lock (_gate)
            {
                PromoteStartedSuccessor();
                return _current;
            }
        }
    }

    /// <summary>Pesma zakazana posle trenutne koja još nije krenula; <see langword="null"/> ako je nema.</summary>
    public EngineTrack? ScheduledTrack
    {
        get
        {
            lock (_gate)
            {
                PromoteStartedSuccessor();
                return _scheduled;
            }
        }
    }

    public AudioOutputState OutputState => _output.State;

    /// <summary>Koliko puta je izlaz ponovo otvoren posle otkaza ili promene uređaja.</summary>
    public long OutputRecoveryCount => _output.RecoveryCount;

    /// <summary>
    /// Izabrani izlazni uređaj (Id; null ili prazno je podrazumevani Windows uređaj). Dok izabrani nije dostupan, zvuk
    /// ide na podrazumevani, a kad se vrati, ponovo na njega. Promena važi odmah, bez prekida pesme; frekvencija
    /// miksera ostaje ista (WASAPI konvertuje).
    /// </summary>
    public string? OutputDeviceId
    {
        get => _output.PreferredDeviceId;
        set => _output.PreferredDeviceId = value;
    }

    /// <summary>Izabrani uređaj nije dostupan, pa zvuk ide na podrazumevani.</summary>
    public bool IsUsingFallbackDevice => _output.IsUsingFallbackDevice;

    /// <summary>Položaj slajdera glasnoće (0–1); pretvara se u pojačanje preko <see cref="VolumeCurve"/>.</summary>
    public float Volume
    {
        get => Volatile.Read(ref _volumeLevel);
        set
        {
            _volume.Gain = VolumeCurve.ToGain(value);
            Volatile.Write(ref _volumeLevel, value);
        }
    }

    /// <summary>Balans: −1 samo levi kanal, 0 sredina, 1 samo desni.</summary>
    public float Balance
    {
        get => _balance.Balance;
        set => _balance.Balance = value;
    }

    /// <summary>
    /// Koliko se kraj pesme preklapa sa početkom zakazane sledeće (crossfade, najviše
    /// <see cref="AudioEngineOptions.MaxCrossfadeDuration"/>); <see cref="TimeSpan.Zero"/> je gapless.
    /// Važi odmah, i za već zakazanu pesmu dok prelaz ne počne. Deck-ovi napravljeni posle promene dobijaju bafer
    /// dovoljan da se tačan kraj pesme zna pre početka prelaza; kod starijeg, manjeg bafera prelaz počne kad se kraj
    /// sazna, pa je kraći.
    /// </summary>
    public TimeSpan CrossfadeDuration
    {
        get
        {
            lock (_gate)
            {
                return _crossfadeDuration;
            }
        }

        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, AudioEngineOptions.MaxCrossfadeDuration);

            lock (_gate)
            {
                _crossfadeDuration = value;
                _mixer.CrossfadeFrames = ToFrames(value);
            }
        }
    }

    /// <summary>
    /// Spektar zvuka koji se upravo čuje (uračunato <see cref="OutputLatency"/>), u <paramref name="bands"/> opsega od
    /// niskih ka visokim tonovima, svaki 0–1 (<see cref="SpectrumAnalyzer"/>). Glasnoća ne utiče na njega. Kad izlaz ne
    /// radi (stop, pauza posle utišavanja) vraća <see langword="false"/> i opsege postavi na nulu.
    /// </summary>
    public bool ReadSpectrum(Span<float> bands)
    {
        if (!IsVisualizationActive)
        {
            bands.Clear();
            return false;
        }

        lock (_visualizationGate)
        {
            var samples = _visualizationSamples.AsSpan(0, SpectrumAnalyzer.FftSize);
            _visualizationTap.CopyLatest(samples, _visualizationDelayFrames);
            _spectrumAnalyzer.Analyze(samples, bands);
        }

        return true;
    }

    /// <summary>
    /// Talasni oblik zvuka koji se upravo čuje (poslednjih <see cref="WaveformWindow"/>, mono, −1–1), raspoređen na
    /// <paramref name="samples"/> tačaka, za osciloskop. Kad izlaz ne radi vraća <see langword="false"/> i tačke postavi
    /// na nulu.
    /// </summary>
    public bool ReadWaveform(Span<float> samples)
    {
        if (!IsVisualizationActive || samples.IsEmpty)
        {
            samples.Clear();
            return false;
        }

        lock (_visualizationGate)
        {
            var window = _visualizationSamples.AsSpan(0, _waveformFrames);
            _visualizationTap.CopyLatest(window, _visualizationDelayFrames);
            for (var i = 0; i < samples.Length; i++)
            {
                samples[i] = Math.Clamp(window[(int)((long)i * window.Length / samples.Length)], -1f, 1f);
            }
        }

        return true;
    }

    private bool IsVisualizationActive => !_isDisposed && _output.State == AudioOutputState.Playing;

    /// <summary>Ukupan broj underrun-a svih deck-ova od pokretanja (dijagnostika).</summary>
    public long UnderrunCount
    {
        get
        {
            lock (_gate)
            {
                return _removedUnderrunCount + _mixer.Inputs.Sum(input => ((Deck)input.Source).UnderrunCount);
            }
        }
    }

    /// <summary>
    /// Otvara izvor u pozadini, pravi deck i čeka da se napuni za početak; pesma još ne svira.
    /// Koristi se i za učitavanje sledeće pesme unapred.
    /// </summary>
    /// <exception cref="AudioFileOpenException">Izvor ne može da se otvori (greška otvarača se prosleđuje).</exception>
    public async Task<EngineTrack> PrepareAsync(
        AudioSourceOpener opener,
        TimeSpan startPosition = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(opener);
        ArgumentOutOfRangeException.ThrowIfLessThan(startPosition, TimeSpan.Zero);
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        var deck = await CreateDeckAsync(opener, startPosition, cancellationToken).ConfigureAwait(false);

        lock (_gate)
        {
            if (_isDisposed)
            {
                deck.Dispose();
                ObjectDisposedException.ThrowIf(true, this);
            }

            var track = new EngineTrack(this, opener, deck);
            _tracks.Add(track);
            return track;
        }
    }

    /// <summary>Priprema lokalni fajl (ili fajl iz keša) preko <see cref="AudioEngineOptions.FileOpener"/>.</summary>
    async Task<IEngineTrack> IPlaybackEngine.PrepareAsync(
        PlayableMedia media,
        TimeSpan startPosition,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(media);

        var opener = _options.FileOpener;
        return await PrepareAsync(() => opener.Open(media.FilePath), startPosition, cancellationToken).ConfigureAwait(false);
    }

    void IPlaybackEngine.Play(IEngineTrack track) => Play(AsEngineTrack(track));

    void IPlaybackEngine.ScheduleNext(IEngineTrack track) => ScheduleNext(AsEngineTrack(track));

    bool IPlaybackEngine.Unschedule(IEngineTrack track) => track is EngineTrack engineTrack && Unschedule(engineTrack);

    void IPlaybackEngine.SetTrackGain(IEngineTrack track, double gainDecibels) => SetTrackGain(AsEngineTrack(track), gainDecibels);

    void IPlaybackEngine.SetTrackGain(IEngineTrack track, double gainDecibels, bool immediate) =>
        SetTrackGain(AsEngineTrack(track), gainDecibels, immediate);

    /// <summary>
    /// Pušta pripremljenu pesmu odmah, umesto trenutne: stara se kratko utišava, nova kreće odmah (od sredine pesme sa
    /// kratkim fade-om). Ako je engine bio pauziran, nastavlja da svira. Zakazana pesma tako kreće odmah, ne čekajući
    /// kraj trenutne. Za trenutnu pesmu samo nastavlja posle pauze, a pesmu koja se još utišava u crossfade-u sklanja
    /// kratkim fade-om.
    /// </summary>
    public void Play(EngineTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            EnsurePrepared(track);
            PromoteStartedSuccessor();

            // Ako je zakazana pesma upravo krenula, otkazivanje ne uspe i ona postaje trenutna.
            if (ReferenceEquals(track, _scheduled))
            {
                UnscheduleCore();
            }

            if (ReferenceEquals(track, _current))
            {
                RetireInputs(keep: track.Input, immediately: _state == AudioEngineState.Paused);
                ResumeCore();
                return;
            }

            // Druga zakazana pesma ostaje samo pripremljena; vlasnik je zatvara ili pušta.
            UnscheduleCore();
            CancelPendingSeek();
            var wasPaused = _state == AudioEngineState.Paused;
            RetireInputs(keep: null, immediately: wasPaused);
            StartInput(track, wasPaused);
        }
    }

    /// <summary>
    /// Zakazuje pripremljenu pesmu posle trenutne: kreće sama na početku crossfade-a (<see cref="CrossfadeDuration"/> pre
    /// kraja trenutne, najviše pola svake pesme), odnosno odmah posle poslednjeg okvira trenutne (gapless), i tada stiže
    /// <see cref="TrackStarted"/>. Ranije zakazana pesma ostaje samo pripremljena. Bez trenutne pesme kreće odmah
    /// (<see cref="TrackStarted"/> stiže i tada). Dok je engine pauziran, prelaz čeka nastavak.
    /// </summary>
    /// <exception cref="InvalidOperationException">Pesma nije pripremljena u ovom engine-u, završena je ili već svira.</exception>
    public void ScheduleNext(EngineTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            EnsurePrepared(track);
            PromoteStartedSuccessor();

            if (ReferenceEquals(track, _current) || ReferenceEquals(track, _scheduled))
            {
                return;
            }

            if (track.Input is not null)
            {
                throw new InvalidOperationException("Pesma već svira (utišava se); zakazati se može samo pripremljena pesma.");
            }

            UnscheduleCore();

            if (_current is null)
            {
                StartInput(track, wasPaused: false);
                (_startedTracks ??= []).Add(track);
                return;
            }

            var input = MixerInput.CreateSuccessor(track.Deck, _current.Input, track.Gain);
            track.Input = input;
            _scheduled = track;
            _mixer.Add(input);
        }
    }

    /// <summary>
    /// Otkazuje zakazanu pesmu ako prelaz još nije počeo; pesma ostaje pripremljena (<see cref="Play"/> je pušta, a
    /// <see cref="EngineTrack.Dispose"/> zatvara). Vraća <see langword="false"/> ako pesma nije zakazana, npr. zato što
    /// je upravo krenula (tada je trenutna, a <see cref="TrackStarted"/> stiže).
    /// </summary>
    public bool Unschedule(EngineTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);

        lock (_gate)
        {
            if (_isDisposed)
            {
                return false;
            }

            PromoteStartedSuccessor();
            return ReferenceEquals(track, _scheduled) && UnscheduleCore();
        }
    }

    /// <summary>
    /// Pojačanje pesme (normalizacija glasnoće) u dB; nula ne menja zvuk. Dok se pesma ne čuje (pripremljena, zakazana
    /// a još nije krenula, utišana pauzom) važi odmah, a dok svira menja se glatko, za
    /// <see cref="AudioEngineOptions.TrackGainRampDuration"/>. Važi i za deck-ove koje kasnije napravi seek. Za završenu
    /// pesmu ne radi ništa.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Pojačanje nije konačno ili je van opsega <see cref="MinTrackGainDecibels"/>–<see cref="MaxTrackGainDecibels"/>.
    /// </exception>
    public void SetTrackGain(EngineTrack track, double gainDecibels) => SetTrackGain(track, gainDecibels, immediate: false);

    /// <summary>
    /// Kao <see cref="SetTrackGain(EngineTrack, double)"/>; uz <paramref name="immediate"/> se pesma koja svira menja za
    /// <see cref="ImmediateGainRamp"/> (pojačanje prati slajder glasnoće, koji takođe važi odmah).
    /// </summary>
    public void SetTrackGain(EngineTrack track, double gainDecibels, bool immediate)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (!double.IsFinite(gainDecibels) || gainDecibels < MinTrackGainDecibels || gainDecibels > MaxTrackGainDecibels)
        {
            throw new ArgumentOutOfRangeException(
                nameof(gainDecibels),
                gainDecibels,
                $"Pojačanje pesme mora biti između {MinTrackGainDecibels} i {MaxTrackGainDecibels} dB.");
        }

        lock (_gate)
        {
            if (_isDisposed || !_tracks.Contains(track))
            {
                return;
            }

            PromoteStartedSuccessor();

            var gain = Decibels.ToGain(gainDecibels);
            track.SetGain(gainDecibels, gain);

            if (track.Input is { } input)
            {
                var ramp = immediate ? _immediateGainRampFrames : _trackGainRampFrames;
                input.TrackGain.FadeTo(gain, IsAudible(input) ? ramp : 0);
            }
        }
    }

    /// <summary>
    /// Premotava trenutnu pesmu: nov deck na ciljnoj poziciji se pripremi u pozadini, pa se kratko pretopi sa starim.
    /// Do tada <see cref="EngineTrack.Position"/> pokazuje cilj. Novi seek, druga pesma ili stop poništavaju ovaj.
    /// Bez trenutne pesme ne radi ništa. Ako izvor ne može ponovo da se otvori, stari deck svira dalje, a greška se baca.
    /// Zakazana pesma ostaje zakazana posle novog deck-a.
    /// </summary>
    public async Task SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(position, TimeSpan.Zero);

        EngineTrack track;
        CancellationTokenSource seekCancellation;
        long version;

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            PromoteStartedSuccessor();

            if (_current is null)
            {
                return;
            }

            track = _current;
            CancelPendingSeek();
            seekCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _seekCancellation = seekCancellation;
            version = ++_seekVersion;
            track.SetPendingSeek(position);
        }

        try
        {
            Deck deck;
            try
            {
                deck = await CreateDeckAsync(track.Opener, position, seekCancellation.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Zamenio ga je noviji seek, druga pesma ili stop.
                return;
            }
            catch
            {
                lock (_gate)
                {
                    if (version == _seekVersion)
                    {
                        track.ClearPendingSeek();
                    }
                }

                throw;
            }

            lock (_gate)
            {
                PromoteStartedSuccessor();

                if (_isDisposed || version != _seekVersion || !ReferenceEquals(track, _current))
                {
                    deck.Dispose();
                    return;
                }

                SwapDeck(track, deck);
            }
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_seekCancellation, seekCancellation))
                {
                    _seekCancellation = null;
                }
            }

            seekCancellation.Dispose();
        }
    }

    /// <summary>Kratko utišava i pauzira; pesma ostaje na poziciji na kojoj je utihnula.</summary>
    public void Pause()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            if (_state != AudioEngineState.Playing)
            {
                return;
            }

            _state = AudioEngineState.Paused;
            _pauseFader.Envelope.FadeTo(0f, _pauseFadeFrames);
        }
    }

    /// <summary>Nastavlja pauziranu pesmu sa kratkim fade-om.</summary>
    public void Resume()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            ResumeCore();
        }
    }

    /// <summary>
    /// Kratko utišava i zatvara sve pesme koje sviraju; engine ostaje bez trenutne pesme. Zakazana pesma ostaje samo
    /// pripremljena.
    /// </summary>
    public void Stop()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            // Ako je zakazana upravo krenula, postaje trenutna i zaustavlja se sa ostalima.
            UnscheduleCore();
            CancelPendingSeek();
            var wasPaused = _state == AudioEngineState.Paused;
            _current = null;
            _state = AudioEngineState.Stopped;
            RetireInputs(keep: null, immediately: wasPaused);

            if (wasPaused)
            {
                // Ulazi su već uklonjeni, pa vraćanje pune jačine nema šta da pusti.
                _pauseFader.Envelope.FadeTo(1f, 0);
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            CancelPendingSeek();
        }

        _maintenanceTimer.Dispose();

        // Prvo izlaz: posle njega audio nit više ne čita deck-ove.
        _output.Dispose();

        lock (_gate)
        {
            foreach (var input in _mixer.Inputs)
            {
                _mixer.Remove(input);
                input.Dispose();
            }

            foreach (var track in _tracks)
            {
                track.Input = null;
                track.Deck.Dispose();
                track.MarkDone();
            }

            _tracks.Clear();
            _current = null;
            _scheduled = null;
            _startedTracks = null;
            _state = AudioEngineState.Stopped;
        }

        _ownedFactory?.Dispose();
    }

    /// <summary>Zatvara pesmu odmah (poziva <see cref="EngineTrack.Dispose"/>).</summary>
    internal void Release(EngineTrack track)
    {
        lock (_gate)
        {
            if (!_tracks.Contains(track))
            {
                return;
            }

            PromoteStartedSuccessor();

            // Zakazana pesma se samo otkaže i zatvori; ako je upravo krenula, zatvara se kao trenutna.
            if (ReferenceEquals(track, _scheduled) && UnscheduleCore())
            {
                _tracks.Remove(track);
                track.Deck.Dispose();
                track.MarkDone();
                return;
            }

            _tracks.Remove(track);

            if (ReferenceEquals(track, _current))
            {
                // Bez trenutne pesme zakazana ne bi nikad krenula; ostaje samo pripremljena.
                UnscheduleCore();
                CancelPendingSeek();
                _current = null;
                _state = AudioEngineState.Stopped;
                _pauseFader.Envelope.FadeTo(1f, 0);
            }

            if (track.Input is { } input)
            {
                track.Input = null;
                RemoveInput(input);
            }
            else
            {
                track.Deck.Dispose();
            }

            track.MarkDone();
        }
    }

    private static EngineTrack AsEngineTrack(IEngineTrack track) =>
        track as EngineTrack ?? throw new ArgumentException("Pesma nije pripremljena u ovom engine-u.", nameof(track));

    private async Task<Deck> CreateDeckAsync(AudioSourceOpener opener, TimeSpan startPosition, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var deckOptions = GetDeckOptions();

        // Otvaranje je I/O: u pozadini, i bez prekida usred otvaranja, da otvoren izvor ne ostane bez vlasnika.
        var deck = await Task.Run(
            () =>
            {
                var source = opener() ?? throw new InvalidOperationException("Otvarač izvora je vratio null.");
                return new Deck(source, SampleRate, deckOptions, startPosition);
            },
            CancellationToken.None).ConfigureAwait(false);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            deck.Start();
            await deck.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
            return deck;
        }
        catch
        {
            deck.Dispose();
            throw;
        }
    }

    // Uz crossfade bafer mora da primi ceo prelaz i rezervu, da se tačan kraj pesme zna pre početka prelaza.
    private DeckOptions GetDeckOptions()
    {
        TimeSpan crossfade;
        lock (_gate)
        {
            crossfade = _crossfadeDuration;
        }

        var needed = crossfade + AudioEngineOptions.CrossfadeBufferMargin;
        return crossfade > TimeSpan.Zero && needed > _options.Deck.BufferDuration
            ? _options.Deck with { BufferDuration = needed }
            : _options.Deck;
    }

    // Poziva se samo dok se drži _gate.
    private void EnsurePrepared(EngineTrack track)
    {
        if (!_tracks.Contains(track))
        {
            throw new InvalidOperationException("Pesma nije pripremljena u ovom engine-u ili je već završena; pripremi je ponovo.");
        }
    }

    // Poziva se samo dok se drži _gate. Pesma postaje trenutna i svira odmah.
    private void StartInput(EngineTrack track, bool wasPaused)
    {
        // Pesma od sredine kreće sa fade-om, da ne klikne; posle pauze to radi fade pauze.
        var fadeIn = track.Deck.StartFrame > 0 && !wasPaused;
        var input = new MixerInput(track.Deck, fadeIn ? 0f : 1f, track.Gain);
        if (fadeIn)
        {
            input.Fade.FadeTo(1f, _manualFadeFrames);
        }

        track.Input = input;
        _mixer.Add(input);
        _current = track;

        if (wasPaused)
        {
            _pauseFader.Envelope.FadeTo(1f, _pauseFadeFrames);
        }

        _state = AudioEngineState.Playing;
        _output.Play();
    }

    // Poziva se samo dok se drži _gate.
    private void SwapDeck(EngineTrack track, Deck deck)
    {
        var playing = _state == AudioEngineState.Playing;
        var input = new MixerInput(deck, playing ? 0f : 1f, track.Gain);
        if (playing)
        {
            input.Fade.FadeTo(1f, _manualFadeFrames);
        }

        var oldInput = track.Input;
        var oldDeck = track.Deck;

        // Nov deck se veže za pesmu pre uklanjanja starog, pa uklanjanje starog nije "kraj pesme".
        track.Deck = deck;
        track.Input = input;
        track.ClearPendingSeek();
        _mixer.Add(input);

        // Zakazana pesma od sada čeka kraj novog deck-a; stari se samo sklanja.
        if (_scheduled?.Input is { } waiting)
        {
            waiting.Predecessor = input;
        }

        if (oldInput is null)
        {
            oldDeck.Dispose();
        }
        else if (playing)
        {
            oldInput.FadeOutAndFinish(_manualFadeFrames);
        }
        else
        {
            // Pauziran izlaz se ne čuje: stari deck se sklanja odmah.
            RemoveInput(oldInput);
        }
    }

    // Poziva se samo dok se drži _gate. Ulaz se čuje: čita se, a izlaz nije utišan pauzom.
    private bool IsAudible(MixerInput input) =>
        input.HasStarted && !(_state == AudioEngineState.Paused && _pauseFader.Envelope.IsSilent);

    // Poziva se samo dok se drži _gate.
    private void ResumeCore()
    {
        if (_state != AudioEngineState.Paused)
        {
            return;
        }

        _state = AudioEngineState.Playing;
        _output.Play();
        _pauseFader.Envelope.FadeTo(1f, _pauseFadeFrames);
    }

    // Poziva se samo dok se drži _gate. Sklanja sve ulaze osim zadatog i zakazane pesme.
    // Gotov ulaz se samo uklanja (ili ga uklanja održavanje), pa ostaje "odsviran do kraja".
    private void RetireInputs(MixerInput? keep, bool immediately)
    {
        var scheduled = _scheduled?.Input;
        foreach (var input in _mixer.Inputs)
        {
            if (ReferenceEquals(input, keep) || ReferenceEquals(input, scheduled))
            {
                continue;
            }

            if (immediately)
            {
                RemoveInput(input);
            }
            else if (!input.IsRetiring && !input.IsFinished)
            {
                input.FadeOutAndFinish(_manualFadeFrames);
            }
        }
    }

    // Poziva se samo dok se drži _gate.
    // Zakazana pesma koja je krenula (ili sigurno kreće, jer je prethodna odsvirana do kraja) postaje trenutna.
    private void PromoteStartedSuccessor()
    {
        if (_scheduled is not { Input: { } input } next)
        {
            return;
        }

        if (!input.HasStarted && input.Predecessor is { HasEndedNaturally: false })
        {
            return;
        }

        CancelPendingSeek();
        _scheduled = null;
        _current = next;
        (_startedTracks ??= []).Add(next);
    }

    // Poziva se samo dok se drži _gate. Otkazuje zakazanu pesmu, koja ostaje samo pripremljena.
    // Vraća false ako je zakazana pesma upravo krenula; tada je postala trenutna.
    private bool UnscheduleCore()
    {
        var hadScheduled = _scheduled is not null;
        PromoteStartedSuccessor();

        if (_scheduled is not { Input: { } input } scheduled)
        {
            return !hadScheduled;
        }

        if (!input.TryCancelStart())
        {
            // Audio nit je upravo pokrenula prelaz.
            PromoteStartedSuccessor();
            return false;
        }

        _scheduled = null;
        scheduled.Input = null;

        // Ne zatvara deck: pesma ostaje pripremljena i može da se pusti novim ulazom.
        _mixer.Remove(input);
        return true;
    }

    // Poziva se samo dok se drži _gate. Vraća pesmu koja je time odsvirana do kraja, ako je ima.
    private EngineTrack? RemoveInput(MixerInput input)
    {
        _mixer.Remove(input);

        var deck = (Deck)input.Source;
        _removedUnderrunCount += deck.UnderrunCount;
        input.Dispose();

        EngineTrack? owner = null;
        foreach (var track in _tracks)
        {
            if (ReferenceEquals(track.Input, input))
            {
                owner = track;
                break;
            }
        }

        if (owner is null)
        {
            // Deck zamenjen seek-om: pesma ide dalje sa novim.
            return null;
        }

        owner.Input = null;
        owner.MarkDone();
        _tracks.Remove(owner);

        if (!ReferenceEquals(owner, _current))
        {
            return null;
        }

        _current = null;
        _state = AudioEngineState.Stopped;
        return input.IsRetiring ? null : owner;
    }

    private void Maintain()
    {
        List<EngineTrackEndedEventArgs>? ended = null;
        List<Exception>? replacedErrors = null;
        List<EngineTrack>? started;

        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            // Pre sklanjanja gotovih: pesma posle koje je zakazana krenula nije "kraj", nego prelaz.
            PromoteStartedSuccessor();

            foreach (var input in _mixer.Inputs)
            {
                if (!input.IsFinished)
                {
                    continue;
                }

                var error = ((Deck)input.Source).Error;
                if (RemoveInput(input) is { } track)
                {
                    (ended ??= []).Add(new EngineTrackEndedEventArgs(track, error));
                }
                else if (error is not null && input.HasEndedNaturally)
                {
                    // Pesma posle koje je sledeća već krenula: greška ide samo u log.
                    (replacedErrors ??= []).Add(error);
                }
            }

            started = _startedTracks;
            _startedTracks = null;
            PauseOutputWhenSilent();
        }

        foreach (var error in replacedErrors ?? [])
        {
            LogTrackDecodeFailed(_logger, error);
        }

        foreach (var track in started ?? [])
        {
            RaiseTrackStarted(new EngineTrackStartedEventArgs(track));
        }

        foreach (var args in ended ?? [])
        {
            if (args.Error is not null)
            {
                LogTrackDecodeFailed(_logger, args.Error);
            }

            RaiseTrackEnded(args);
        }
    }

    // Poziva se samo dok se drži _gate.
    private void PauseOutputWhenSilent()
    {
        var silent = _state switch
        {
            AudioEngineState.Paused => _pauseFader.Envelope.IsSilent,
            AudioEngineState.Stopped => _mixer.Inputs.Count == 0,
            _ => false,
        };

        // Pauziran izlaz ne drži računar budnim i ne troši procesor.
        if (silent && _output.State == AudioOutputState.Playing)
        {
            _output.Pause();
        }
    }

    private void RaiseTrackStarted(EngineTrackStartedEventArgs args)
    {
        try
        {
            TrackStarted?.Invoke(this, args);
        }
#pragma warning disable CA1031 // Slušalac ne sme da obori tajmer održavanja; greška ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogTrackStartedHandlerFailed(_logger, exception);
        }
    }

    private void RaiseTrackEnded(EngineTrackEndedEventArgs args)
    {
        try
        {
            TrackEnded?.Invoke(this, args);
        }
#pragma warning disable CA1031 // Slušalac ne sme da obori tajmer održavanja; greška ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogTrackEndedHandlerFailed(_logger, exception);
        }
    }

    // Poziva se samo dok se drži _gate.
    private void CancelPendingSeek()
    {
        _seekVersion++;
        _seekCancellation?.Cancel();
        _seekCancellation = null;
        _current?.ClearPendingSeek();
    }

    private int ToFrames(TimeSpan duration) => (int)Math.Round(duration.TotalSeconds * SampleRate);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Dekoder je pukao usred pesme; odsvirano je ono što je dekodovano.")]
    private static partial void LogTrackDecodeFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Slušalac događaja TrackEnded je bacio izuzetak.")]
    private static partial void LogTrackEndedHandlerFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Slušalac događaja TrackStarted je bacio izuzetak.")]
    private static partial void LogTrackStartedHandlerFailed(ILogger logger, Exception exception);
}
