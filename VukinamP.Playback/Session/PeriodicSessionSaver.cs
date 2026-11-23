using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace VukinamP.Playback.Session;

/// <summary>
/// Periodično čuva sesiju (stanje i plejliste; podrazumevano na 30 s), ne samo pri izlasku, pa pad programa ne briše
/// sesiju ni tranziciju. Snimak se upisuje samo ako se promenio od poslednjeg uspešnog upisa.
/// </summary>
/// <remarks>
/// <para>
/// Snimak stanja (<c>snapshot</c>) se poziva sa niti tajmera, pa mora biti bezbedan za čitanje sa druge niti:
/// kontroler drži poslednje nepromenljivo stanje u polju koje se samo zamenjuje (npr. <see cref="Volatile"/>).
/// Plejliste i stanje moraju biti iz istog trenutka, pa ih snimak daje zajedno.
/// </para>
/// <para>
/// Upisi se ne preklapaju. Ako je prethodni upis još u toku kad tajmer otkuca, taj otkucaj se preskače.
/// Neuspeo upis se upisuje u log i ponavlja se na sledećem otkucaju. <see cref="DisposeAsync"/> zaustavlja tajmer
/// i radi poslednji upis (izlazak iz programa).
/// </para>
/// </remarks>
public sealed partial class PeriodicSessionSaver : IAsyncDisposable
{
    private readonly ISessionSnapshotStore _store;
    private readonly Func<SessionSnapshot> _snapshot;
    private readonly ILogger _logger;
    private readonly ITimer _timer;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lock _timerLock = new();

    private SessionSaveOptions _options;
    private SessionSnapshot? _lastSaved;
    private bool _isStarted;
    private int _isDisposed;

    /// <param name="store">Gde se stanje čuva.</param>
    /// <param name="snapshot">Vraća trenutno stanje; poziva se sa niti tajmera.</param>
    /// <param name="timeProvider">Izvor vremena (u testovima lažni).</param>
    /// <param name="options">Interval čuvanja.</param>
    /// <param name="lastSaved">Stanje za koje se zna da je već zapisano (npr. upravo učitano), da se ne upisuje ponovo.</param>
    /// <param name="logger">Log za neuspele upise.</param>
    public PeriodicSessionSaver(
        ISessionSnapshotStore store,
        Func<SessionSnapshot> snapshot,
        TimeProvider timeProvider,
        SessionSaveOptions options,
        SessionSnapshot? lastSaved = null,
        ILogger<PeriodicSessionSaver>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(options);

        _store = store;
        _snapshot = snapshot;
        _options = options;
        _lastSaved = lastSaved;
        _logger = logger ?? NullLogger<PeriodicSessionSaver>.Instance;
        _timer = timeProvider.CreateTimer(OnTick, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public SessionSaveOptions Options => _options;

    /// <summary>Pokreće periodično čuvanje; ponovni poziv ne radi ništa.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _isDisposed) != 0, this);

        lock (_timerLock)
        {
            if (_isStarted)
            {
                return;
            }

            _isStarted = true;
            _timer.Change(_options.Interval, _options.Interval);
        }
    }

    /// <summary>Menja interval; važi odmah (sledeći upis je jedan novi interval od sada).</summary>
    public void UpdateOptions(SessionSaveOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _isDisposed) != 0, this);

        lock (_timerLock)
        {
            _options = options;
            if (_isStarted)
            {
                _timer.Change(options.Interval, options.Interval);
            }
        }
    }

    /// <summary>
    /// Odmah upisuje stanje ako se promenilo (npr. pre gašenja računara). Čeka upis koji je u toku.
    /// Vraća <see langword="true"/> ako je stanje upisano. Greška pri upisu se prosleđuje pozivaocu.
    /// </summary>
    public async Task<bool> SaveNowAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await SaveIfChangedAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Zaustavlja tajmer i radi poslednji upis. Greška pri upisu ide u log, ne baca se.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
        {
            return;
        }

        await _timer.DisposeAsync().ConfigureAwait(false);

        try
        {
            await SaveNowAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Gašenje programa ne sme da padne zbog upisa sesije; greška ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFinalSaveFailed(_logger, exception);
        }
    }

    private void OnTick(object? state)
    {
        if (Volatile.Read(ref _isDisposed) == 0)
        {
            _ = TickAsync();
        }
    }

    private async Task TickAsync()
    {
        // Upis u toku: ovaj otkucaj se preskače, sledeći će uhvatiti novije stanje.
        if (!await _gate.WaitAsync(0).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await SaveIfChangedAsync(CancellationToken.None).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Tajmer ne sme da obori program; neuspeo upis se ponavlja na sledećem otkucaju.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogPeriodicSaveFailed(_logger, exception);
        }
        finally
        {
            _gate.Release();
        }
    }

    // Poziva se samo dok se drži _gate.
    private async Task<bool> SaveIfChangedAsync(CancellationToken cancellationToken)
    {
        var state = _snapshot() ?? throw new InvalidOperationException("Snimak stanja sesije je null.");
        if (state.Equals(_lastSaved))
        {
            return false;
        }

        await _store.SaveAsync(state, cancellationToken).ConfigureAwait(false);
        _lastSaved = state;
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Periodično čuvanje sesije nije uspelo; pokušaće se ponovo.")]
    private static partial void LogPeriodicSaveFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Čuvanje sesije pri izlasku nije uspelo.")]
    private static partial void LogFinalSaveFailed(ILogger logger, Exception exception);
}
