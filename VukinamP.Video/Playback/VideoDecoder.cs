using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Video.Decoding;
using VukinamP.Video.Frames;

namespace VukinamP.Video.Playback;

/// <summary>
/// Dekoduje sliku na svojoj niti, nekoliko slika ispred vremena koje se prikazuje, i daje sliku za zadato vreme.
/// Vreme zadaje prikaz (<see cref="GetFrame"/>, iz vremena zvuka preko <see cref="VideoTimeline"/>), pa slika prati zvuk:
/// stoji u pauzi, premotava se sa zvukom i preskače slike koje kasne.
/// </summary>
/// <remarks>
/// <para>
/// Dekoder premotava (<see cref="IVideoFrameSource.Seek"/>) kad vreme ode unazad pre slika koje ima, ili unapred dalje od
/// <see cref="VideoDecoderOptions.SeekAheadThreshold"/>; manji skok unapred samo dekoduje redom i ne kopira slike koje
/// kasne. Praznina na početku videa (prva slika kasnije od nule) nije razlog za premotavanje.
/// </para>
/// <para>
/// <see cref="GetFrame"/> i crtanje slike koju vrati idu na istoj niti (UI): slika važi do sledećeg poziva, kad se
/// njen niz vraća u <see cref="VideoFramePool"/>. Greška izvora zaustavlja dekodovanje (<see cref="Error"/>, log), a
/// poslednja slika ostaje.
/// </para>
/// </remarks>
public sealed partial class VideoDecoder : IDisposable
{
    /// <summary>Koliko <see cref="Dispose"/> čeka dekoder nit (spor disk); posle toga nit sama zatvara izvor.</summary>
    public static readonly TimeSpan DisposeTimeout = TimeSpan.FromSeconds(1);

    private const int ExtraPooledFrames = 2;

    private readonly IVideoFrameSource _source;
    private readonly VideoDecoderOptions _options;
    private readonly ILogger _logger;
    private readonly VideoFramePool _pool;
    private readonly Lock _gate = new();
    private readonly Queue<VideoFrame> _queue = new();
    private readonly AutoResetEvent _wake = new(initialState: false);
    private readonly Thread _thread;

    // Deli se pod bravom: slika koja se prikazuje i da li je od pre poslednjeg premotavanja.
    private VideoFrame? _presented;
    private bool _isPresentedStale;

    private long _targetTicks;
    private volatile bool _isStopping;
    private volatile bool _isEndOfStream;
    private volatile Exception? _error;
    private int _seekCount;
    private bool _isDisposed;

    // Samo dekoder nit: gde je čitač postavljen, kraj poslednje pročitane slike i početak prve pročitane posle toga.
    private TimeSpan _readerStart;
    private TimeSpan _decodedEnd;
    private TimeSpan? _firstReadStart;

    /// <param name="source">Izvor slika; dekoder ga preuzima i zatvara.</param>
    /// <param name="startTime">Vreme od koga dekodovanje kreće (npr. nastavak pesme od zapamćene pozicije).</param>
    /// <param name="options">Red slika i pravila premotavanja.</param>
    /// <param name="logger">Za grešku izvora.</param>
    public VideoDecoder(IVideoFrameSource source, TimeSpan startTime = default, VideoDecoderOptions? options = null, ILogger<VideoDecoder>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        _options = options ?? VideoDecoderOptions.Default;
        _logger = logger ?? NullLogger<VideoDecoder>.Instance;
        _pool = new VideoFramePool(_options.QueueCapacity + ExtraPooledFrames);
        _targetTicks = Math.Max(0, startTime.Ticks);
        Info = source.Info;

        _thread = new Thread(Run) { IsBackground = true, Name = "VukinamP video decoder" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    /// <summary>Opis videa (veličina, broj slika u sekundi, kodek) iz vremena otvaranja.</summary>
    public VideoStreamInfo Info { get; }

    /// <summary>Greška izvora; posle nje dekoder više ne dekoduje.</summary>
    public Exception? Error => _error;

    /// <summary>Video je dekodovan do kraja (posle premotavanja unazad dekoduje se ponovo).</summary>
    public bool IsEndOfStream => _isEndOfStream;

    /// <summary>Koliko puta je dekoder premotao izvor (za testove i dijagnostiku).</summary>
    public int SeekCount => Volatile.Read(ref _seekCount);

    /// <summary>Broj dekodovanih slika koje čekaju prikaz.</summary>
    public int QueuedCount
    {
        get
        {
            lock (_gate)
            {
                return _queue.Count;
            }
        }
    }

    /// <summary>
    /// Slika za vreme <paramref name="videoTime"/>: poslednja dekodovana čiji je početak do tog vremena. Dok takva ne
    /// stigne (početak, premotavanje) ostaje prethodna, a bez nje <see langword="null"/>. Zadato vreme je i cilj
    /// dekodera. Ne čeka.
    /// </summary>
    public VideoFrame? GetFrame(TimeSpan videoTime)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        Volatile.Write(ref _targetTicks, Math.Max(0, videoTime.Ticks));

        VideoFrame? presented;
        lock (_gate)
        {
            while (_queue.TryPeek(out var next) && next.Timestamp <= videoTime)
            {
                _queue.Dequeue();
                if (_presented is not null)
                {
                    _pool.Return(_presented);
                }

                _presented = next;
                _isPresentedStale = false;
            }

            presented = _presented;
        }

        // Mesto u redu ili novo vreme (premotavanje): dekoder odmah nastavlja.
        _wake.Set();
        return presented;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _isStopping = true;
        _wake.Set();

        // Nit zatvara izvor kad izađe; ako visi (spor disk), zatvoriće ga kasnije sama.
        if (_thread.Join(DisposeTimeout))
        {
            _wake.Dispose();
        }
    }

    private void Run()
    {
        try
        {
            while (!_isStopping)
            {
                var target = TimeSpan.FromTicks(Volatile.Read(ref _targetTicks));
                if (NeedsSeek(target))
                {
                    SeekTo(target);
                    continue;
                }

                if (_isEndOfStream || QueuedCount >= _options.QueueCapacity)
                {
                    _wake.WaitOne(_options.IdleWait);
                    continue;
                }

                var result = _source.ReadFrame(target, _pool);
                switch (result.Status)
                {
                    case VideoReadStatus.Frame:
                        _firstReadStart ??= result.Start;
                        _decodedEnd = result.End;
                        lock (_gate)
                        {
                            _queue.Enqueue(result.Frame!);
                        }

                        break;
                    case VideoReadStatus.Skipped:
                        _firstReadStart ??= result.Start;
                        _decodedEnd = result.End;
                        break;
                    default:
                        _isEndOfStream = true;
                        break;
                }
            }
        }
#pragma warning disable CA1031 // Greška izvora (dekoder, disk) ne sme da obori program; zvuk ide dalje, slika staje.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            _error = exception;
            LogDecodeFailed(_logger, exception);
        }
        finally
        {
            _source.Dispose();
        }
    }

    private bool NeedsSeek(TimeSpan target)
    {
        // Najranija slika koja još postoji: prikazana (ako nije od pre premotavanja), pa prva u redu; bez njih mesto čitača.
        TimeSpan available;
        lock (_gate)
        {
            if (_presented is not null && !_isPresentedStale)
            {
                available = _presented.Timestamp;
            }
            else if (_queue.TryPeek(out var first))
            {
                available = first.Timestamp;
            }
            else
            {
                available = _decodedEnd > _readerStart ? _decodedEnd : _readerStart;
            }
        }

        var tolerance = _options.BackwardTolerance;
        if (target < available - tolerance)
        {
            // Slike pre "available" su bile pročitane (pa potrošene) ili su pre mesta čitača; inače je to praznina na
            // početku videa i premotavanje ne bi pomoglo.
            var wasConsumed = _firstReadStart is { } firstRead && firstRead < available;
            if (wasConsumed || target < _readerStart - tolerance)
            {
                return true;
            }
        }

        // Posle premotavanja čitač kreće od ključne slike pre cilja, pa se računa od mesta čitača.
        var decoded = _decodedEnd > _readerStart ? _decodedEnd : _readerStart;
        return !_isEndOfStream && target > decoded + _options.SeekAheadThreshold;
    }

    private void SeekTo(TimeSpan target)
    {
        _source.Seek(target);
        lock (_gate)
        {
            while (_queue.TryDequeue(out var frame))
            {
                _pool.Return(frame);
            }

            // Prikazana slika ostaje dok ne stigne nova, ali više ne određuje šta postoji.
            _isPresentedStale = true;
        }

        _readerStart = target;
        _decodedEnd = target;
        _firstReadStart = null;
        _isEndOfStream = false;
        Interlocked.Increment(ref _seekCount);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Dekodovanje slike je prekinuto greškom; zvuk ide dalje.")]
    private static partial void LogDecodeFailed(ILogger logger, Exception exception);
}
