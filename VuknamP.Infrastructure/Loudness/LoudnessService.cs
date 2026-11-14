using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VuknamP.Core.Loudness;
using VuknamP.Core.Media;

namespace VuknamP.Infrastructure.Loudness;

/// <summary>
/// Glasnoća pesama sa kešom: izmeren fajl (putanja, veličina, vreme izmene) se pamti u memoriji i na disku, pa se
/// svaki fajl meri samo jednom. Merenja idu jedno po jedno, redom kojim su tražena, na sopstvenoj niti sniženog
/// prioriteta, da ne otimaju procesor reprodukciji i UI-ju.
/// </summary>
/// <remarks>
/// <para>
/// Isti fajl se ne meri dvaput istovremeno: drugi zahtev čeka isto merenje. Merenje koje više niko ne čeka (pesma je
/// preskočena) se prekida ili izbacuje iz reda, a fajl se meri ponovo kad zatreba. Neuspelo merenje se ne pamti;
/// razlog ide u log, a zahtev dobija null.
/// </para>
/// <para>
/// Keš čuva najviše zadati broj fajlova (<see cref="DefaultMaxEntries"/>); kad se napuni, briše se onaj koji je
/// najduže nekorišćen. Upis na disk je odložen (<see cref="DefaultSaveDelay"/> posle poslednje promene) i atomski;
/// neuspeo upis se ponavlja posle <see cref="RetryDelay"/>, a <see cref="DisposeAsync"/> radi poslednji upis.
/// </para>
/// </remarks>
public sealed partial class LoudnessService : ILoudnessProvider, IAsyncDisposable
{
    /// <summary>Oko 300 bajtova memorije po unosu, pa pun keš zauzima nekoliko MB.</summary>
    public const int DefaultMaxEntries = 10_000;

    public static readonly TimeSpan DefaultSaveDelay = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    private const string WorkerThreadName = "VuknamP loudness";

    // Merenje je pozadinski posao: dekoder pesme koja svira (iznad normalnog) i UI uvek imaju prednost.
    private const ThreadPriority WorkerThreadPriority = ThreadPriority.BelowNormal;

    // Koliko gašenje čeka nit merenja; prekid se proverava posle svakog komada zvuka, pa obično stigne odmah.
    private static readonly TimeSpan DisposeJoinTimeout = TimeSpan.FromSeconds(2);

    private readonly ILoudnessAnalyzer _analyzer;
    private readonly LoudnessCacheStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly int _maxEntries;
    private readonly TimeSpan _saveDelay;
    private readonly ITimer _saveTimer;
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private readonly SemaphoreSlim _queued = new(0);
    private readonly Dictionary<string, LoudnessCacheEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MeasureJob> _jobs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<MeasureJob> _queue = new();

    // Merenje unapred (Prefetch): fajlovi koji se mere kad nema pravih zahteva, i prekid tekućeg takvog merenja.
    private readonly Queue<string> _background = new();
    private readonly HashSet<string> _backgroundSet = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _backgroundCancellation;

    private Thread? _worker;
    private bool _isDirty;
    private bool _isDisposed;

    /// <param name="analyzer">Meri glasnoću fajla (dekoduje ga ceo).</param>
    /// <param name="cacheFile">Puna putanja fajla keša (dobija se od <c>IAppPaths.LoudnessCacheFile</c>).</param>
    /// <param name="timeProvider">Za odloženi upis i vreme korišćenja (u testovima lažni).</param>
    /// <param name="logger">Log za neuspela merenja i upise.</param>
    /// <param name="maxEntries">Najviše fajlova u kešu.</param>
    /// <param name="saveDelay">Koliko posle poslednje promene se keš upisuje na disk.</param>
    public LoudnessService(
        ILoudnessAnalyzer analyzer,
        string cacheFile,
        TimeProvider? timeProvider = null,
        ILogger<LoudnessService>? logger = null,
        int maxEntries = DefaultMaxEntries,
        TimeSpan? saveDelay = null)
    {
        ArgumentNullException.ThrowIfNull(analyzer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxEntries);

        _analyzer = analyzer;
        _logger = logger ?? NullLogger<LoudnessService>.Instance;
        _store = new LoudnessCacheStore(cacheFile, _logger);
        _timeProvider = timeProvider ?? TimeProvider.System;
        _maxEntries = maxEntries;
        _saveDelay = saveDelay ?? DefaultSaveDelay;
        ArgumentOutOfRangeException.ThrowIfLessThan(_saveDelay, TimeSpan.Zero);

        _saveTimer = _timeProvider.CreateTimer(_ => OnSaveTimer(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Puna putanja fajla keša.</summary>
    public string CacheFile => _store.FilePath;

    /// <summary>Broj fajlova u kešu.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>Broj merenja koja čekaju ili traju.</summary>
    public int PendingCount
    {
        get
        {
            lock (_gate)
            {
                return _jobs.Count;
            }
        }
    }

    /// <summary>Broj fajlova koji čekaju merenje unapred.</summary>
    public int BackgroundCount
    {
        get
        {
            lock (_gate)
            {
                return _background.Count;
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Meri se jedan po jedan, na istoj niti sniženog prioriteta, samo kad nema pravih zahteva; pravi zahtev prekida
    /// tekuće merenje unapred (fajl se vraća u red). Keš se ne puni preko granice.
    /// </remarks>
    public void Prefetch(IReadOnlyList<string> filePaths)
    {
        ArgumentNullException.ThrowIfNull(filePaths);

        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            var added = 0;
            foreach (var filePath in filePaths)
            {
                if (_entries.Count + _background.Count >= _maxEntries)
                {
                    break;
                }

                string path;
                try
                {
                    path = Path.GetFullPath(filePath);
                }
                catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    continue;
                }

                if (_entries.ContainsKey(path) || _jobs.ContainsKey(path) || !_backgroundSet.Add(path))
                {
                    continue;
                }

                _background.Enqueue(path);
                added++;
            }

            if (added > 0)
            {
                _queued.Release(added);
                EnsureWorker();
            }
        }
    }

    /// <summary>Broj zahteva koji čekaju neko merenje (dijagnostika).</summary>
    public int WaiterCount
    {
        get
        {
            lock (_gate)
            {
                return _jobs.Values.Sum(job => job.Waiters);
            }
        }
    }

    /// <summary>
    /// Učitava keš sa diska (glavni fajl, pa rezervna kopija, pa prazan); zove se jednom, pri pokretanju. Unosi izmereni
    /// pre učitavanja ostaju. Vraća broj fajlova u kešu.
    /// </summary>
    public async Task<int> LoadAsync(CancellationToken cancellationToken = default)
    {
        var loaded = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);

        lock (_gate)
        {
            foreach (var entry in loaded)
            {
                var path = Path.GetFullPath(entry.Path);
                if (!_entries.ContainsKey(path))
                {
                    _entries[path] = entry with { Path = path };
                }
            }

            if (_entries.Count > _maxEntries)
            {
                TrimToCapacity();
                MarkDirty();
            }

            return _entries.Count;
        }
    }

    /// <inheritdoc/>
    public Task<TrackLoudness?> GetLoudnessAsync(PlayableMedia media, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(media);

        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<TrackLoudness?>(cancellationToken);
        }

        // Čitanje podataka o fajlu je I/O (mrežni disk ume da kasni), pa ni ono ne ide na nit pozivaoca.
        return Task.Run(() => GetLoudnessCoreAsync(media.FilePath, cancellationToken), cancellationToken);
    }

    /// <summary>Upisuje keš na disk odmah, ako ima promena.</summary>
    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        await _saveGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            LoudnessCacheEntry[] snapshot;
            lock (_gate)
            {
                if (!_isDirty)
                {
                    return;
                }

                snapshot = [.. _entries.Values];
                _isDirty = false;
            }

            try
            {
                await _store.SaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                lock (_gate)
                {
                    _isDirty = true;
                }

                throw;
            }
        }
        finally
        {
            _saveGate.Release();
        }
    }

    /// <summary>Prekida merenja, zaustavlja nit merenja i upisuje keš poslednji put.</summary>
    public async ValueTask DisposeAsync()
    {
        Thread? worker;
        MeasureJob[] jobs;

        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            worker = _worker;
            jobs = [.. _jobs.Values, .. _queue];
            _jobs.Clear();
            _queue.Clear();
            _background.Clear();
            _backgroundSet.Clear();
            _backgroundCancellation?.Cancel();

            foreach (var job in jobs)
            {
                job.Abandon();
            }
        }

        _queued.Release();
        var workerStopped = worker is null || worker.Join(DisposeJoinTimeout);

        await _saveTimer.DisposeAsync().ConfigureAwait(false);

        try
        {
            await SaveAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Gašenje ne sme da padne zbog keša; najgore je ponovno merenje.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFinalSaveFailed(_logger, exception);
        }

        _store.Dispose();
        _saveGate.Dispose();

        // Nit koja nije stigla da izađe (merenje visi na sporom disku) još čeka na semaforu; on ostaje njoj.
        if (workerStopped)
        {
            _queued.Dispose();
        }
    }

    private async Task<TrackLoudness?> GetLoudnessCoreAsync(string filePath, CancellationToken cancellationToken)
    {
        var path = Path.GetFullPath(filePath);

        FileIdentity identity;
        try
        {
            if (!FileIdentity.TryRead(path, out identity))
            {
                return null;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogFileUnreadable(_logger, path, exception);
            return null;
        }

        MeasureJob job;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            if (_entries.TryGetValue(path, out var entry) && entry.Identity == identity)
            {
                _entries[path] = entry with { LastUsed = _timeProvider.GetUtcNow() };
                MarkDirty();
                return entry.Loudness;
            }

            // Merenje starije verzije fajla (izmenjen u međuvremenu) se ne deli: ide do kraja za sebe.
            if (!_jobs.TryGetValue(path, out var existing) || existing.Identity != identity)
            {
                existing = new MeasureJob(path, identity);
                _jobs[path] = existing;
                _queue.Enqueue(existing);
                _queued.Release();
                EnsureWorker();

                // Pesma koja treba sada ima prednost nad merenjem unapred.
                _backgroundCancellation?.Cancel();
            }

            job = existing;
            job.Waiters++;
        }

        try
        {
            return await job.Completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            ReleaseWaiter(job);
        }
    }

    // Poziva se samo dok se drži _gate.
    private void EnsureWorker()
    {
        if (_worker is not null)
        {
            return;
        }

        var worker = new Thread(RunWorker)
        {
            IsBackground = true,
            Name = WorkerThreadName,
            Priority = WorkerThreadPriority,
        };

        // Dekoderi Media Foundation-a rade u MTA.
        if (OperatingSystem.IsWindows())
        {
            worker.SetApartmentState(ApartmentState.MTA);
        }
        _worker = worker;
        worker.Start();
    }

    private void ReleaseWaiter(MeasureJob job)
    {
        lock (_gate)
        {
            if (--job.Waiters > 0 || job.Completion.Task.IsCompleted)
            {
                return;
            }

            // Niko više ne čeka: merenje se prekida (ili ne počinje), a fajl se meri ponovo kad zatreba.
            if (_jobs.TryGetValue(job.Path, out var current) && ReferenceEquals(current, job))
            {
                _jobs.Remove(job.Path);
            }

            job.Abandon();
        }
    }

    // Semafor broji poslove u oba reda; pravi zahtevi idu pre merenja unapred.
    private void RunWorker()
    {
        while (true)
        {
            _queued.Wait();

            MeasureJob? job = null;
            string? background = null;
            CancellationTokenSource? cancellation = null;
            lock (_gate)
            {
                if (_isDisposed)
                {
                    return;
                }

                if (_queue.Count > 0)
                {
                    job = _queue.Dequeue();
                    if (job.IsAbandoned)
                    {
                        job.Dispose();
                        continue;
                    }
                }
                else if (_background.Count > 0)
                {
                    background = _background.Dequeue();
                    _backgroundSet.Remove(background);
                    if (_jobs.ContainsKey(background))
                    {
                        continue;
                    }

                    cancellation = new CancellationTokenSource();
                    _backgroundCancellation = cancellation;
                }
                else
                {
                    continue;
                }
            }

            if (job is not null)
            {
                Measure(job);
            }
            else
            {
                MeasureInBackground(background!, cancellation!);
            }
        }
    }

    // Merenje unapred: izmeren fajl ide u keš; prekinuto (stigao je pravi zahtev) se vraća na kraj reda.
    private void MeasureInBackground(string path, CancellationTokenSource cancellation)
    {
        try
        {
            if (!FileIdentity.TryRead(path, out var identity))
            {
                return;
            }

            lock (_gate)
            {
                if (_isDisposed || (_entries.TryGetValue(path, out var entry) && entry.Identity == identity))
                {
                    return;
                }
            }

            var loudness = _analyzer.Analyze(path, cancellation.Token);
            lock (_gate)
            {
                if (!_isDisposed)
                {
                    Store(new LoudnessCacheEntry(path, identity, loudness, _timeProvider.GetUtcNow()));
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            lock (_gate)
            {
                if (!_isDisposed && _backgroundSet.Add(path))
                {
                    _background.Enqueue(path);
                    _queued.Release();
                }
            }
        }
#pragma warning disable CA1031 // Fajl koji ne može da se izmeri unapred samo ostaje neizmeren; meri se ponovo kad zatreba.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogPrefetchFailed(_logger, path, exception);
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_backgroundCancellation, cancellation))
                {
                    _backgroundCancellation = null;
                }
            }

            cancellation.Dispose();
        }
    }

    private void Measure(MeasureJob job)
    {
        TrackLoudness? loudness = null;

        try
        {
            loudness = _analyzer.Analyze(job.Path, job.Token);
        }
        catch (OperationCanceledException) when (job.Token.IsCancellationRequested)
        {
            // Napušteno merenje; zahtevi su već dobili prekid.
        }
#pragma warning disable CA1031 // Neuspelo merenje znači samo da pesma svira bez normalizacije; razlog ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogMeasureFailed(_logger, job.Path, exception);
        }

        lock (_gate)
        {
            if (_jobs.TryGetValue(job.Path, out var current) && ReferenceEquals(current, job))
            {
                _jobs.Remove(job.Path);
            }

            // Izmeren fajl se pamti i kad ga više niko ne čeka: merenje je već plaćeno.
            if (loudness is not null && !_isDisposed)
            {
                Store(new LoudnessCacheEntry(job.Path, job.Identity, loudness, _timeProvider.GetUtcNow()));
            }

            job.Completion.TrySetResult(loudness);
        }

        job.Dispose();
    }

    // Poziva se samo dok se drži _gate.
    private void Store(LoudnessCacheEntry entry)
    {
        _entries[entry.Path] = entry;
        TrimToCapacity();
        MarkDirty();
    }

    // Poziva se samo dok se drži _gate. Briše najduže nekorišćene unose dok keš ne stane u granicu.
    private void TrimToCapacity()
    {
        var excess = _entries.Count - _maxEntries;
        if (excess <= 0)
        {
            return;
        }

        foreach (var stale in _entries.Values.OrderBy(entry => entry.LastUsed).Take(excess).ToList())
        {
            _entries.Remove(stale.Path);
        }
    }

    // Poziva se samo dok se drži _gate. Svaka promena pomera upis, pa niz promena daje jedan upis.
    private void MarkDirty()
    {
        _isDirty = true;
        if (!_isDisposed)
        {
            _saveTimer.Change(_saveDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnSaveTimer() => _ = SaveFromTimerAsync();

    private async Task SaveFromTimerAsync()
    {
        try
        {
            await SaveAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // Gašenje je u toku; poslednji upis radi DisposeAsync.
        }
#pragma warning disable CA1031 // Neuspeo upis keša ne sme da obori tajmer; ponavlja se kasnije.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogSaveFailed(_logger, RetryDelay, exception);

            lock (_gate)
            {
                if (!_isDisposed)
                {
                    _saveTimer.Change(RetryDelay, Timeout.InfiniteTimeSpan);
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Glasnoća fajla '{Path}' ne može da se izmeri.")]
    private static partial void LogMeasureFailed(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Glasnoća fajla '{Path}' ne može da se izmeri unapred.")]
    private static partial void LogPrefetchFailed(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Podaci o fajlu '{Path}' ne mogu da se pročitaju; glasnoća se ne meri.")]
    private static partial void LogFileUnreadable(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Upis keša glasnoće nije uspeo; ponovni pokušaj za {Delay}.")]
    private static partial void LogSaveFailed(ILogger logger, TimeSpan delay, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Poslednji upis keša glasnoće pri gašenju nije uspeo.")]
    private static partial void LogFinalSaveFailed(ILogger logger, Exception exception);

    /// <summary>Jedno merenje u redu: fajl, zahtevi koji ga čekaju, rezultat i prekid.</summary>
    private sealed class MeasureJob(string path, FileIdentity identity) : IDisposable
    {
        private readonly CancellationTokenSource _cancellation = new();
        private int _isDisposed;

        public string Path { get; } = path;

        public FileIdentity Identity { get; } = identity;

        public TaskCompletionSource<TrackLoudness?> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Broj zahteva koji čekaju; menja se samo pod bravom servisa.</summary>
        public int Waiters { get; set; }

        /// <summary>Token merenja; čita ga samo nit merenja, pre nego što zatvori posao.</summary>
        public CancellationToken Token => _cancellation.Token;

        public bool IsAbandoned => Completion.Task.IsCanceled;

        /// <summary>Niko ga više ne čeka: zahtevi dobijaju prekid, a merenje staje. Samo pod bravom servisa.</summary>
        public void Abandon()
        {
            if (Completion.TrySetCanceled() && Volatile.Read(ref _isDisposed) == 0)
            {
                _cancellation.Cancel();
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) == 0)
            {
                _cancellation.Dispose();
            }
        }
    }
}
