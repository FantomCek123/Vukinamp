using System.Diagnostics;
using NAudio.Wave;
using VukinamP.Audio.Buffers;
using VukinamP.Audio.Conversion;
using VukinamP.Audio.Formats;
using VukinamP.Audio.Mixing;

namespace VukinamP.Audio.Decks;

/// <summary>
/// Jedna pesma u engine-u. Dekoder nit čita izvor, pretvara ga u zajednički format (<see cref="MixFormat"/>:
/// kanali u stereo, pa nova frekvencija) i puni ring buffer; audio nit kroz <see cref="Read"/> samo uzima gotove uzorke.
/// </summary>
/// <remarks>
/// <para>
/// Niti: <see cref="Read"/> zove samo audio nit (mikser), i to bez čekanja, zaključavanja i alokacija.
/// <see cref="Start"/> i <see cref="Dispose"/> zove nit kontrolera. Svojstva smeju da se čitaju sa bilo koje niti.
/// </para>
/// <para>
/// Prazan bafer dok dekodovanje traje je underrun: <see cref="Read"/> vrati tišinu (pun traženi broj uzoraka, pa
/// reprodukcija ne staje) i poveća <see cref="UnderrunCount"/>. Kraj pesme: kad je sve dekodovano i pročitano,
/// <see cref="Read"/> vrati manje od traženog i postavi <see cref="IsFinished"/>. Audio nit time samo obeleži deck,
/// a kontroler ga uklanja iz miksera i zove <see cref="Dispose"/>.
/// </para>
/// <para>
/// Greška dekodera (oštećen fajl, nestao disk) ne baca izuzetak ka audio niti: upisuje se u <see cref="Error"/>,
/// dekodovanje staje, a ono što je već dekodovano pušta se do kraja.
/// </para>
/// <para>
/// Deck nema premotavanje u mestu: početna pozicija se zadaje pri pravljenju (<see cref="StartPosition"/>).
/// Pozicije i trajanja se računaju po broju pročitanih okvira, ne po trajanju koje prijavljuje dekoder.
/// </para>
/// </remarks>
public sealed class Deck : ITrackSampleProvider, IDisposable
{
    private const string DecoderThreadName = "VukinamP deck decoder";

    // Dekoder mora da stigne i kad je procesor zauzet; posao je kratak, pa ne guši UI.
    private const ThreadPriority DecoderThreadPriority = ThreadPriority.AboveNormal;

    // Koliko zvuka dekoder obradi odjednom; dovoljno malo da niz ne ide na LOH, dovoljno veliko da ne troši na pozive.
    private static readonly TimeSpan DecodeChunkDuration = TimeSpan.FromMilliseconds(100);

    // Koliko često pun dekoder proverava ima li mesta; bafer od nekoliko sekundi to lako pokriva.
    private static readonly TimeSpan DecoderPollInterval = TimeSpan.FromMilliseconds(50);

    // Koliko Dispose čeka dekoder nit; ako ne stigne (spor disk), nit sama zatvara izvor kad izađe.
    private static readonly TimeSpan DisposeJoinTimeout = TimeSpan.FromSeconds(1);

    private readonly WaveStream _source;
    private readonly ISampleProvider _chain;
    private readonly SampleRingBuffer _ring;
    private readonly int _chunkSamples;
    private readonly int _readyThresholdSamples;
    private readonly long _sourceStartBytes;
    private readonly long _reportedFrames;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Monitor.Wait/PulseAll za buđenje dekodera; zato običan objekat, a ne Lock.
    private readonly object _signal = new();

    private volatile Thread? _decoderThread;
    private volatile bool _isDisposed;
    private volatile bool _isReady;
    private volatile bool _isDecodingComplete;
    private volatile bool _isFinished;
    private Exception? _error;
    private int _isSourceDisposed;

    // Menja ih samo dekoder nit.
    private long _framesDecoded;

    // Menjaju ih samo audio nit.
    private long _framesRead;
    private long _underrunCount;

    /// <summary>Pravi deck nad izvorom; dekodovanje kreće tek sa <see cref="Start"/>.</summary>
    /// <param name="source">
    /// Izvor (npr. iz <see cref="Decoding.AudioFileOpener"/>), PCM ili IEEE float, bilo koji broj kanala i frekvencija.
    /// Deck preuzima vlasništvo i zatvara ga, i kad konstruktor baci izuzetak.
    /// </param>
    /// <param name="sampleRate">Frekvencija zajedničkog formata (frekvencija miksera).</param>
    /// <param name="options">Veličina bafera i predpunjenje; <see langword="null"/> je <see cref="DeckOptions.Default"/>.</param>
    /// <param name="startPosition">Odakle pesma kreće (nastavak pozicije, seek novim deck-om).</param>
    public Deck(WaveStream source, int sampleRate, DeckOptions? options = null, TimeSpan startPosition = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        try
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(startPosition, TimeSpan.Zero);
            if (startPosition > TimeSpan.Zero && !source.CanSeek)
            {
                throw new ArgumentException("Izvor ne podržava premotavanje, pa pesma mora da krene od početka.", nameof(startPosition));
            }

            options ??= DeckOptions.Default;

            _source = source;
            WaveFormat = MixFormat.Create(sampleRate);
            _chain = CreateChain(source, sampleRate);
            _ring = new SampleRingBuffer(ToSamples(options.BufferDuration, sampleRate));
            _chunkSamples = ToSamples(DecodeChunkDuration, sampleRate);

            // Dekoder puni dok ima mesta za ceo komad, pa bafer nikad nije pun do poslednjeg uzorka.
            _readyThresholdSamples = Math.Min(ToSamples(options.PrefillDuration, sampleRate), _ring.Capacity - _chunkSamples);

            StartFrame = ToFrames(startPosition, sampleRate);
            _sourceStartBytes = ToFrames(startPosition, source.WaveFormat.SampleRate) * source.WaveFormat.BlockAlign;
            ReportedDuration = source.CanSeek ? source.TotalTime : TimeSpan.Zero;
            _reportedFrames = ToFrames(ReportedDuration, sampleRate);
        }
        catch
        {
            source.Dispose();
            throw;
        }
    }

    /// <summary>Zajednički format: IEEE float, stereo, frekvencija miksera.</summary>
    public WaveFormat WaveFormat { get; }

    /// <summary>Trajanje koje prijavljuje izvor (kod VBR MP3 približno); samo za prikaz.</summary>
    public TimeSpan ReportedDuration { get; }

    /// <summary>Okvir (u frekvenciji miksera) od koga pesma kreće.</summary>
    public long StartFrame { get; }

    public TimeSpan StartPosition => ToTime(StartFrame);

    /// <summary>
    /// Završava se kad je dekodovano bar <see cref="DeckOptions.PrefillDuration"/>, ili kad dekodovanje stane
    /// (kraj, greška, <see cref="Dispose"/>). Nikad ne baca izuzetak; posle njega proveri <see cref="Error"/>.
    /// </summary>
    public Task Ready => _ready.Task;

    public bool IsStarted => _decoderThread is not null;

    /// <summary>Deck ima dovoljno zvuka za početak (vidi <see cref="Ready"/>).</summary>
    public bool IsReady => _isReady;

    /// <summary>Dekoder je došao do kraja izvora ili je stao zbog greške; više podataka neće biti.</summary>
    public bool IsDecodingComplete => _isDecodingComplete;

    /// <summary>Audio nit je pročitala sve što je dekodovano: deck je gotov i kontroler ga uklanja.</summary>
    public bool IsFinished => _isFinished;

    /// <summary>Greška dekodera; <see langword="null"/> ako je nije bilo.</summary>
    public Exception? Error => Volatile.Read(ref _error);

    /// <summary>Broj okvira koje je dekoder upisao u bafer (od <see cref="StartFrame"/>).</summary>
    public long FramesDecoded => Volatile.Read(ref _framesDecoded);

    /// <summary>Broj okvira koje je audio nit pročitala (od <see cref="StartFrame"/>).</summary>
    public long FramesRead => Volatile.Read(ref _framesRead);

    /// <summary>Broj okvira koji čekaju u baferu.</summary>
    public long BufferedFrames => _ring.Count / MixFormat.Channels;

    public TimeSpan BufferedDuration => ToTime(BufferedFrames);

    /// <summary>
    /// Tačan broj okvira do kraja pesme, kad je dekodovanje gotovo; do tada <see langword="null"/>.
    /// Po njemu se računa početak crossfade-a, ne po prijavljenom trajanju.
    /// </summary>
    public long? RemainingFrames => _isDecodingComplete ? BufferedFrames : null;

    /// <summary>
    /// Dužina cele pesme u okvirima (u frekvenciji miksera): tačna kad je dekodovanje gotovo, a do tada veće od
    /// dekodovanog i prijavljenog trajanja. Služi za ograničenje crossfade-a na pola pesme.
    /// </summary>
    public long LengthFrames
    {
        get
        {
            // Prvo zastavica: posle nje je broj dekodovanih okvira konačan.
            var complete = _isDecodingComplete;
            var decoded = StartFrame + FramesDecoded;
            return complete ? decoded : Math.Max(decoded, _reportedFrames);
        }
    }

    /// <summary>Pozicija onoga što je audio nit pročitala (bez kašnjenja izlaza).</summary>
    public TimeSpan Position => ToTime(StartFrame + FramesRead);

    /// <summary>Koliko puta je audio nit zatekla prazan bafer dok dekodovanje još traje.</summary>
    public long UnderrunCount => Volatile.Read(ref _underrunCount);

    /// <summary>Pokreće dekoder nit. Drugi poziv ne radi ništa.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (_decoderThread is not null)
        {
            return;
        }

        var thread = new Thread(RunDecoder)
        {
            IsBackground = true,
            Name = DecoderThreadName,
            Priority = DecoderThreadPriority,
        };

        // Media Foundation čitač se pravi na ovoj niti pri prvom čitanju i radi u MTA.
        thread.SetApartmentState(ApartmentState.MTA);
        _decoderThread = thread;
        thread.Start();
    }

    /// <summary>
    /// Uzima dekodovane uzorke (samo audio nit). Bez čekanja, zaključavanja i alokacija.
    /// </summary>
    /// <returns>
    /// <paramref name="count"/>, uz tišinu na mestu podataka koji kasne (underrun); manje od toga samo na kraju pesme
    /// ili posle <see cref="Dispose"/>, kada se ostatak odredišta ne dira.
    /// </returns>
    public int Read(float[] buffer, int offset, int count)
    {
        var destination = buffer.AsSpan(offset, count);

        if (_isDisposed)
        {
            _isFinished = true;
            return 0;
        }

        // Samo celi okviri, da se levi i desni kanal nikad ne zamene.
        var wanted = count - (count % MixFormat.Channels);

        // Pre čitanja bafera: ako je dekodovanje već gotovo, sve što će ikad stići već je u baferu.
        var decodingComplete = _isDecodingComplete;
        var read = _ring.Read(destination[..wanted]);
        Volatile.Write(ref _framesRead, _framesRead + (read / MixFormat.Channels));

        if (read == wanted)
        {
            destination[wanted..].Clear();
            return count;
        }

        if (decodingComplete)
        {
            _isFinished = true;
            return read;
        }

        destination[read..].Clear();
        Volatile.Write(ref _underrunCount, _underrunCount + 1);
        return count;
    }

    /// <summary>
    /// Zaustavlja dekoder i zatvara izvor (sa dekoder niti, jer Media Foundation čitač nije za više niti).
    /// Audio nit sme i dalje da zove <see cref="Read"/>: dobija kraj pesme.
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        lock (_signal)
        {
            _isDisposed = true;
            Monitor.PulseAll(_signal);
        }

        var thread = _decoderThread;
        if (thread is null)
        {
            DisposeSource();
            MarkReady();
            return;
        }

        thread.Join(DisposeJoinTimeout);
    }

    private static ISampleProvider CreateChain(WaveStream source, int sampleRate)
    {
        // Prvo kanali pa frekvencija: 5.1 se ne resampluje u šest kanala, a mono i stereo koštaju isto.
        var chain = source.ToSampleProvider();

        if (chain.WaveFormat.Channels != MixFormat.Channels)
        {
            chain = new StereoChannelMixer(chain);
        }

        if (chain.WaveFormat.SampleRate != sampleRate)
        {
            chain = new ResamplingSampleProvider(chain, sampleRate);
        }

        return chain;
    }

    private static long ToFrames(TimeSpan time, int sampleRate) =>
        (long)Math.Round(time.Ticks * (double)sampleRate / TimeSpan.TicksPerSecond);

    private static int ToSamples(TimeSpan time, int sampleRate) =>
        checked((int)ToFrames(time, sampleRate) * MixFormat.Channels);

    private TimeSpan ToTime(long frames) => TimeSpan.FromTicks(frames * TimeSpan.TicksPerSecond / WaveFormat.SampleRate);

    private void RunDecoder()
    {
        try
        {
            if (_sourceStartBytes > 0)
            {
                _source.Position = _sourceStartBytes;
            }

            var chunk = new float[_chunkSamples];

            while (!_isDisposed)
            {
                // Slobodan prostor samo raste (čita ga audio nit), pa ceo komad sigurno staje.
                if (_ring.FreeCount < _chunkSamples)
                {
                    WaitForSpace();
                    continue;
                }

                var read = _chain.Read(chunk, 0, chunk.Length);
                if (read <= 0)
                {
                    _isDecodingComplete = true;
                    break;
                }

                var written = _ring.Write(chunk.AsSpan(0, read));
                Debug.Assert(written == read, "Ring buffer je imao mesta za ceo komad.");

                Volatile.Write(ref _framesDecoded, _framesDecoded + (written / MixFormat.Channels));

                if (!_isReady && _ring.Count >= _readyThresholdSamples)
                {
                    MarkReady();
                }
            }
        }
#pragma warning disable CA1031 // Izuzetak dekodera ne sme da obori program; pesma se završava, a greška ide kontroleru.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            Volatile.Write(ref _error, exception);
            _isDecodingComplete = true;
        }
        finally
        {
            MarkReady();
            DisposeSource();
        }
    }

    private void WaitForSpace()
    {
        lock (_signal)
        {
            if (!_isDisposed)
            {
                Monitor.Wait(_signal, DecoderPollInterval);
            }
        }
    }

    private void MarkReady()
    {
        _isReady = true;
        _ready.TrySetResult();
    }

    private void DisposeSource()
    {
        if (Interlocked.Exchange(ref _isSourceDisposed, 1) != 0)
        {
            return;
        }

        try
        {
            _source.Dispose();
        }
#pragma warning disable CA1031 // Zatvaranje izvora ne sme da obori dekoder nit; zvuk je već dekodovan.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }
}
