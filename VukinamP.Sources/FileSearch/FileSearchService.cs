using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Sources.FileSearch.Everything;

namespace VukinamP.Sources.FileSearch;

/// <summary>
/// Bira izvor rezultata za prozor "Search": Everything kad radi (i podešavanje to dozvoljava), inače sopstveni
/// indeks. Izbor se proverava pri svakoj pretrazi, pa pokretanje ili gašenje programa Everything dok je prozor
/// otvoren menja izvor bez ponovnog otvaranja. Kad Everything ne odgovori, pola minuta se koristi sopstveni indeks.
/// </summary>
public sealed partial class FileSearchService : IFileSearchProvider
{
    private const int SwitchShift = 48;
    private const int RefreshShift = 32;

    private static readonly TimeSpan EverythingFailureBackoff = TimeSpan.FromSeconds(30);

    private readonly IEverythingSearch _everything;
    private readonly LocalFileSearch _local;
    private readonly Func<bool> _useEverything;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly Lock _lock = new();

    private bool _isActive;
    private DateTimeOffset _everythingFailedUntil = DateTimeOffset.MinValue;
    private FileSearchBackend? _lastBackend;
    private EverythingState _lastEverythingState;
    private int _switches;
    private int _refreshes;

    /// <param name="useEverything">Podešavanje "koristi Everything kad radi" (čita se pri svakoj pretrazi).</param>
    public FileSearchService(
        IEverythingSearch everything,
        LocalFileSearch local,
        Func<bool> useEverything,
        TimeProvider timeProvider,
        ILogger<FileSearchService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(everything);
        ArgumentNullException.ThrowIfNull(local);
        ArgumentNullException.ThrowIfNull(useEverything);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _everything = everything;
        _local = local;
        _useEverything = useEverything;
        _time = timeProvider;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    public FileSearchStatus GetStatus()
    {
        var (backend, everythingState) = Choose();
        lock (_lock)
        {
            Track(backend, everythingState);
            if (backend == FileSearchBackend.Everything)
            {
                var state = everythingState == EverythingState.Ready ? FileSearchState.Ready : FileSearchState.Loading;
                return new FileSearchStatus(backend, state, IndexedCount: 0, GetVersion(includeLocal: false));
            }

            var phase = _local.Phase;
            var localState = phase switch
            {
                LocalIndexPhase.Scanning => FileSearchState.Indexing,
                LocalIndexPhase.Loading => FileSearchState.Loading,
                _ => _local.IsLoaded || !_isActive ? FileSearchState.Ready : FileSearchState.Loading,
            };
            var count = phase == LocalIndexPhase.Scanning ? _local.ScannedCount : _local.Count;
            return new FileSearchStatus(backend, localState, count, GetVersion(includeLocal: true));
        }
    }

    public void Activate()
    {
        var (backend, everythingState) = Choose();
        lock (_lock)
        {
            _isActive = true;
            Track(backend, everythingState);
            if (backend == FileSearchBackend.BuiltInIndex)
            {
                _local.Activate();
            }
        }
    }

    public void Deactivate()
    {
        lock (_lock)
        {
            _isActive = false;
        }

        _local.Deactivate();
    }

    public void Refresh(TimeSpan maxAge)
    {
        lock (_lock)
        {
            _refreshes++;
            if (_lastBackend == FileSearchBackend.BuiltInIndex)
            {
                _local.Refresh(maxAge);
            }
        }
    }

    public void InvalidateResults() => _local.InvalidateResults();

    public async Task<FileSearchPage> SearchAsync(FileSearchQuery query, int offset, int count, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (backend, everythingState) = Choose();
        lock (_lock)
        {
            Track(backend, everythingState);
        }

        if (backend == FileSearchBackend.Everything)
        {
            if (everythingState != EverythingState.Ready)
            {
                return FileSearchPage.Empty(query, offset);
            }

            try
            {
                return await _everything.SearchAsync(query, offset, count, cancellationToken).ConfigureAwait(false);
            }
            catch (FileSearchUnavailableException exception)
            {
                LogEverythingFailed(_logger, exception);
                lock (_lock)
                {
                    _everythingFailedUntil = _time.GetUtcNow() + EverythingFailureBackoff;
                    Track(FileSearchBackend.BuiltInIndex, EverythingState.Unavailable);
                }
            }
        }

        return await _local.SearchAsync(query, offset, count, cancellationToken).ConfigureAwait(false);
    }

    // Provera programa Everything šalje poruku (do pola sekunde), pa ide van brave.
    private (FileSearchBackend Backend, EverythingState State) Choose()
    {
        bool canUseEverything;
        lock (_lock)
        {
            canUseEverything = _time.GetUtcNow() >= _everythingFailedUntil;
        }

        if (canUseEverything && _useEverything())
        {
            var state = _everything.GetState();
            if (state != EverythingState.Unavailable)
            {
                return (FileSearchBackend.Everything, state);
            }
        }

        return (FileSearchBackend.BuiltInIndex, EverythingState.Unavailable);
    }

    // Pod bravom. Promena izvora (ili Everything završi učitavanje) menja verziju, pa prozor ponavlja pretragu.
    private void Track(FileSearchBackend backend, EverythingState everythingState)
    {
        if (backend == _lastBackend && everythingState == _lastEverythingState)
        {
            return;
        }

        var previous = _lastBackend;
        _lastBackend = backend;
        _lastEverythingState = everythingState;
        _switches++;

        if (previous != backend)
        {
            if (backend == FileSearchBackend.Everything)
            {
                LogUsingEverything(_logger);
            }
            else
            {
                LogUsingBuiltInIndex(_logger);
            }
        }

        if (backend == FileSearchBackend.BuiltInIndex && previous != backend && _isActive)
        {
            _local.Activate();
        }
    }

    private long GetVersion(bool includeLocal) =>
        unchecked(((long)_switches << SwitchShift) + ((long)_refreshes << RefreshShift) + (includeLocal ? (uint)_local.Version : 0));

    [LoggerMessage(Level = LogLevel.Information, Message = "Pretraga fajlova koristi Everything.")]
    private static partial void LogUsingEverything(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Pretraga fajlova koristi sopstveni indeks (Everything ne radi ili je isključen u podešavanjima).")]
    private static partial void LogUsingBuiltInIndex(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Everything nije odgovorio na upit; pola minuta se koristi sopstveni indeks.")]
    private static partial void LogEverythingFailed(ILogger logger, Exception exception);
}
