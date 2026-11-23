using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Sources.FileSearch.Index;
using VukinamP.Sources.FileSearch.Matching;

namespace VukinamP.Sources.FileSearch;

/// <summary>
/// Sopstvena pretraga diskova, kad Everything ne radi: indeks svih fajlova u memoriji i pretraga po njemu.
/// </summary>
/// <remarks>
/// <para>
/// Indeks postoji samo dok je prozor "Search" otvoren (i <see cref="LocalFileSearchOptions.UnloadDelay"/> posle
/// zatvaranja), jer zauzima desetine MB. Pri otvaranju se prvo učita sačuvan indeks (rezultati su odmah tu), pa se
/// diskovi pročitaju ponovo u pozadini, na niti sniženog prioriteta; novi indeks zameni stari kad je gotov. Prvi put,
/// bez sačuvanog indeksa, rezultati rastu dok čitanje traje. Indeks se čuva posle prvog čitanja i pri oslobađanju.
/// </para>
/// <para>
/// Promene na disku dok je prozor otvoren se ne prate: indeks se čita ponovo kad prozor ponovo dođe u fokus, a
/// stariji je od <see cref="LocalFileSearchOptions.RescanAge"/> (ili na F5).
/// </para>
/// <para>
/// Rezultati poslednje pretrage se pamte: lista traži deo po deo iste pretrage i dobija delove istog snimka, i kad
/// u međuvremenu stigne noviji indeks. Noviji indeks važi za sledeću pretragu ili posle <see cref="InvalidateResults"/>.
/// </para>
/// </remarks>
public sealed partial class LocalFileSearch : IFileSearchSource, IDisposable
{
    private const string RegexTooSlowText = "The regular expression is too slow. Try a simpler one.";

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);

    private readonly LocalFileSearchOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly Lock _lock = new();

    private FileIndex? _index;
    private bool _isDirty;
    private bool _isSaved;
    private DateTimeOffset _scannedAt = DateTimeOffset.MinValue;
    private Task _worker = Task.CompletedTask;
    private CancellationTokenSource? _workerStop;
    private ITimer? _unloadTimer;
    private bool _isActive;
    private bool _isDisposed;
    private int _version;
    private ResultsComputation? _results;
    private volatile LocalIndexPhase _phase;
    private volatile int _scannedCount;

    public LocalFileSearch(LocalFileSearchOptions options, TimeProvider timeProvider, ILogger<LocalFileSearch>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _options = options;
        _time = timeProvider;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>Raste kad se indeks promeni (nov snimak, oslobađanje) ili čitanje stane; tada treba ponoviti pretragu.</summary>
    public int Version => Volatile.Read(ref _version);

    public LocalIndexPhase Phase => _phase;

    /// <summary>Koliko je stavki pročitano u čitanju diskova koje traje.</summary>
    public int ScannedCount => _scannedCount;

    /// <summary>Da li je indeks u memoriji.</summary>
    public bool IsLoaded
    {
        get
        {
            lock (_lock)
            {
                return _index is not null;
            }
        }
    }

    /// <summary>Broj stavki u trenutnom indeksu.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _index?.Count ?? 0;
            }
        }
    }

    /// <summary>Prozor je otvoren: indeks se učitava i osvežava ako je star; oslobađanje se otkazuje.</summary>
    public void Activate()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isActive = true;
            _unloadTimer?.Dispose();
            _unloadTimer = null;
            StartScanIfStale(_options.RescanAge);
        }
    }

    /// <summary>Prozor je zatvoren: indeks se oslobađa posle <see cref="LocalFileSearchOptions.UnloadDelay"/>.</summary>
    public void Deactivate()
    {
        lock (_lock)
        {
            if (_isDisposed || !_isActive)
            {
                return;
            }

            _isActive = false;
            _unloadTimer?.Dispose();
            _unloadTimer = _time.CreateTimer(_ => Unload(), null, _options.UnloadDelay, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Čita diskove ponovo ako je indeks stariji od <paramref name="maxAge"/> (nula: uvek, osim dok čitanje traje).</summary>
    public void Refresh(TimeSpan maxAge)
    {
        lock (_lock)
        {
            if (_isActive && !_isDisposed)
            {
                StartScanIfStale(maxAge);
            }
        }
    }

    /// <summary>Zaboravlja zapamćene rezultate, pa sledeća pretraga ide po najnovijem indeksu.</summary>
    public void InvalidateResults()
    {
        lock (_lock)
        {
            _results?.Dispose();
            _results = null;
        }
    }

    public async Task<FileSearchPage> SearchAsync(FileSearchQuery query, int offset, int count, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        ResultsComputation computation;
        lock (_lock)
        {
            if (_results is { } current && current.Query == query)
            {
                computation = current;
            }
            else if (_index is { } index)
            {
                _results?.Dispose();
                computation = new ResultsComputation(index, query);
                _results = computation;
            }
            else
            {
                return FileSearchPage.Empty(query, offset);
            }
        }

        var results = await computation.Results.WaitAsync(cancellationToken).ConfigureAwait(false);
        if (results.Error is not null)
        {
            return new FileSearchPage(query, 0, offset, [], results.Error);
        }

        var ids = results.Ids;
        var end = (int)Math.Min(ids.Length, (long)offset + count);
        var items = new List<FileSearchItem>(Math.Max(0, end - offset));
        for (var i = offset; i < end; i++)
        {
            items.Add(computation.Index.CreateItem(ids[i]));
        }

        return new FileSearchPage(query, ids.Length, offset, items);
    }

    public void Dispose()
    {
        Task worker;
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _unloadTimer?.Dispose();
            _unloadTimer = null;
            _workerStop?.Cancel();
            worker = _worker;
            _results?.Dispose();
            _results = null;
        }

        WaitQuietly(worker);

        FileIndex? index;
        bool isDirty;
        lock (_lock)
        {
            index = _index;
            isDirty = _isDirty;
        }

        if (index is not null && isDirty)
        {
            SaveIndex(index);
        }

        _workerStop?.Dispose();
    }

    private static void WaitQuietly(Task task)
    {
        try
        {
            task.Wait(StopTimeout);
        }
        catch (AggregateException)
        {
            // Greška posla je već u logu; prekid je očekivan.
        }
    }

    private static SearchResults Compute(FileIndex index, FileSearchQuery query, CancellationToken cancellationToken)
    {
        if (!CompiledSearch.TryCompile(query, out var search, out var error))
        {
            return new SearchResults([], error);
        }

        try
        {
            return new SearchResults(index.Search(search, query.Sort, cancellationToken), Error: null);
        }
        catch (RegexMatchTimeoutException)
        {
            return new SearchResults([], RegexTooSlowText);
        }
    }

    // Poziva se pod bravom.
    private void StartScanIfStale(TimeSpan maxAge)
    {
        if (!_worker.IsCompleted)
        {
            return;
        }

        var load = _index is null;
        if (!load && _time.GetUtcNow() - _scannedAt < maxAge)
        {
            return;
        }

        _workerStop?.Dispose();
        _workerStop = new CancellationTokenSource();
        var token = _workerStop.Token;
        _worker = Task.Factory.StartNew(() => Work(load, token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private void Work(bool load, CancellationToken cancellationToken)
    {
        // Čitanje diskova ne sme da otima procesor ni muzici ni prozoru.
        Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
        try
        {
            if (load)
            {
                LoadSaved();
            }

            cancellationToken.ThrowIfCancellationRequested();
            Scan(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Prozor je zatvoren ili program izlazi.
        }
#pragma warning disable CA1031 // Greška u pozadini ne sme da obori program; ide u log, a stari indeks ostaje.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogScanFailed(_logger, exception);
        }
        finally
        {
            _phase = LocalIndexPhase.Idle;
            Interlocked.Increment(ref _version);
        }
    }

    private void LoadSaved()
    {
        if (_options.IndexFile is not { } file)
        {
            return;
        }

        _phase = LocalIndexPhase.Loading;
        var started = Stopwatch.GetTimestamp();
        var loaded = FileIndexStore.TryLoad(file, out var problem);
        if (loaded is null)
        {
            if (problem is not null)
            {
                LogIndexFileRejected(_logger, file, problem);
            }

            return;
        }

        lock (_lock)
        {
            if (_index is null)
            {
                _index = loaded;
                _isDirty = false;
                _isSaved = true;
                Interlocked.Increment(ref _version);
            }
        }

        var seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
        LogIndexLoaded(_logger, loaded.Count, seconds);
    }

    private void Scan(CancellationToken cancellationToken)
    {
        _phase = LocalIndexPhase.Scanning;
        _scannedCount = 0;

        bool isProgressive;
        lock (_lock)
        {
            isProgressive = _index is null;
        }

        var builder = new FileIndexBuilder();
        var started = Stopwatch.GetTimestamp();
        var lastPublish = _time.GetTimestamp();
        FileIndexScanner.Scan(
            _options.GetRoots(),
            builder,
            () =>
            {
                _scannedCount = builder.Count;
                if (isProgressive && _time.GetElapsedTime(lastPublish) >= _options.PublishInterval)
                {
                    Publish(builder.Publish(_time.GetUtcNow().UtcDateTime, isComplete: false));
                    lastPublish = _time.GetTimestamp();
                }
            },
            cancellationToken);

        _scannedCount = builder.Count;
        var index = builder.Publish(_time.GetUtcNow().UtcDateTime, isComplete: true);
        bool shouldSave;
        lock (_lock)
        {
            _index = index;
            _isDirty = true;
            _scannedAt = _time.GetUtcNow();
            Interlocked.Increment(ref _version);

            // Prvi indeks se čuva odmah, da posle pada programa ne mora opet da se pravi; ostali pri oslobađanju.
            shouldSave = !_isSaved;
        }

        var seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
        LogScanned(_logger, index.Count, seconds);
        if (shouldSave)
        {
            SaveIndex(index);
        }
    }

    private void Publish(FileIndex index)
    {
        lock (_lock)
        {
            _index = index;
            _isDirty = true;
            Interlocked.Increment(ref _version);
        }
    }

    private void SaveIndex(FileIndex index)
    {
        if (_options.IndexFile is not { } file || !index.IsComplete)
        {
            return;
        }

        try
        {
            var started = Stopwatch.GetTimestamp();
            FileIndexStore.Save(index, file);
            lock (_lock)
            {
                if (ReferenceEquals(_index, index))
                {
                    _isDirty = false;
                }

                _isSaved = true;
            }

            var seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
            LogIndexSaved(_logger, index.Count, seconds);
        }
        catch (IOException exception)
        {
            LogIndexSaveFailed(_logger, file, exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            LogIndexSaveFailed(_logger, file, exception);
        }
    }

    // Tajmer: prozor je dugo zatvoren. Čitanje se prekida, indeks se sačuva (ako je noviji od sačuvanog) i oslobađa.
    private void Unload()
    {
        Task worker;
        lock (_lock)
        {
            if (_isActive || _isDisposed)
            {
                return;
            }

            _workerStop?.Cancel();
            worker = _worker;
        }

        WaitQuietly(worker);

        FileIndex? index;
        bool isDirty;
        lock (_lock)
        {
            if (_isActive || _isDisposed)
            {
                return;
            }

            index = _index;
            isDirty = _isDirty;
            _index = null;
            _isDirty = false;
            _results?.Dispose();
            _results = null;
            _unloadTimer?.Dispose();
            _unloadTimer = null;
            Interlocked.Increment(ref _version);
        }

        if (index is null)
        {
            return;
        }

        if (isDirty)
        {
            SaveIndex(index);
        }

        LogUnloaded(_logger, index.Count);

        // Blokovi indeksa su veliki nizovi; pozadinsko čišćenje ih vraća sistemu bez zaustavljanja ostalih niti.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Indeks fajlova za pretragu napravljen: {Count} stavki za {Seconds:F1} s.")]
    private static partial void LogScanned(ILogger logger, int count, double seconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sačuvan indeks fajlova učitan: {Count} stavki za {Seconds:F1} s.")]
    private static partial void LogIndexLoaded(ILogger logger, int count, double seconds);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Indeks fajlova sačuvan: {Count} stavki za {Seconds:F1} s.")]
    private static partial void LogIndexSaved(ILogger logger, int count, double seconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Indeks fajlova ({Count} stavki) oslobođen posle zatvaranja prozora pretrage.")]
    private static partial void LogUnloaded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sačuvan indeks fajlova {File} se ne koristi: {Problem}. Pravi se nov.")]
    private static partial void LogIndexFileRejected(ILogger logger, string file, string problem);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Indeks fajlova nije mogao da se sačuva u {File}.")]
    private static partial void LogIndexSaveFailed(ILogger logger, string file, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Čitanje diskova za pretragu nije uspelo.")]
    private static partial void LogScanFailed(ILogger logger, Exception exception);

    private readonly record struct SearchResults(int[] Ids, string? Error);

    // Rezultati jedne pretrage nad jednim snimkom; dele ih svi zahtevi za delove liste.
    private sealed class ResultsComputation : IDisposable
    {
        private readonly CancellationTokenSource _stop = new();

        public ResultsComputation(FileIndex index, FileSearchQuery query)
        {
            Index = index;
            Query = query;
            var token = _stop.Token;
            Results = Task.Run(() => Compute(index, query, token), token);
            Results.ContinueWith(_ => _stop.Dispose(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        public FileIndex Index { get; }

        public FileSearchQuery Query { get; }

        public Task<SearchResults> Results { get; }

        // Nova pretraga prekida staru; ko je još čeka, dobija prekid (rezultat mu ionako više ne treba).
        public void Dispose()
        {
            try
            {
                _stop.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Pretraga je već gotova.
            }
        }
    }
}
