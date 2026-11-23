using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Core.Settings;

namespace VukinamP.Infrastructure.Settings;

/// <summary>
/// Trenutne vrednosti podešavanja uz proveru, obaveštenja o promenama i odloženo čuvanje.
/// </summary>
/// <remarks>
/// <para>
/// Vrednosti su u nepromenljivom snimku koji se samo zamenjuje, pa čitanje (<see cref="GetValue{T}"/>) ne zaključava
/// i bezbedno je sa bilo koje niti. Pre <see cref="LoadAsync"/> sva podešavanja su podrazumevana.
/// </para>
/// <para>
/// <see cref="Apply"/> proverava sve vrednosti pa ih primenjuje zajedno (sve ili ništa), uz jedno obaveštenje
/// <see cref="Changed"/> koje nosi samo stvarne promene. Obaveštenje ide sinhrono, na niti pozivaoca, a izuzetak
/// jednog slušaoca ide u log i ne sprečava ostale.
/// </para>
/// <para>
/// Čuvanje je odloženo (<see cref="DefaultSaveDelay"/>): svaka promena pomera tajmer, pa vučenje slajdera ne piše
/// po disku na svaku sličicu. <see cref="SaveAsync"/> upisuje odmah, a <see cref="DisposeAsync"/> radi poslednji upis.
/// Neuspeo upis se ponavlja posle <see cref="RetryDelay"/>.
/// </para>
/// </remarks>
public sealed partial class SettingsService : ISettings, IAsyncDisposable
{
    public static readonly TimeSpan DefaultSaveDelay = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    private readonly SettingsCatalog _catalog;
    private readonly ISettingsStore _store;
    private readonly ILogger _logger;
    private readonly TimeSpan _saveDelay;
    private readonly ITimer _timer;
    private readonly Lock _writeLock = new();
    private readonly SemaphoreSlim _saveGate = new(1, 1);

    private ImmutableDictionary<string, object> _values;
    private int _isDirty;
    private int _isDisposed;

    /// <param name="catalog">Sva podešavanja programa.</param>
    /// <param name="store">Gde se vrednosti čuvaju.</param>
    /// <param name="timeProvider">Izvor vremena za odloženo čuvanje (u testovima lažni).</param>
    /// <param name="saveDelay">Koliko posle poslednje promene se upisuje na disk; podrazumevano <see cref="DefaultSaveDelay"/>.</param>
    /// <param name="logger">Log za neuspele upise i slušaoce koji bacaju izuzetak.</param>
    public SettingsService(
        SettingsCatalog catalog,
        ISettingsStore store,
        TimeProvider? timeProvider = null,
        TimeSpan? saveDelay = null,
        ILogger<SettingsService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(store);
        if (saveDelay is { } delay)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);
        }

        _catalog = catalog;
        _store = store;
        _saveDelay = saveDelay ?? DefaultSaveDelay;
        _logger = logger ?? NullLogger<SettingsService>.Instance;
        _values = DefaultValues(catalog);
        _timer = (timeProvider ?? TimeProvider.System)
            .CreateTimer(OnSaveTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public event EventHandler<SettingsChangedEventArgs>? Changed;

    public SettingsCatalog Catalog => _catalog;

    /// <summary>
    /// Učitava zapamćene vrednosti; podešavanja koja nisu zapamćena (ili su neispravna) ostaju podrazumevana.
    /// Ako se vrednosti razlikuju od trenutnih, šalje <see cref="Changed"/>. Ne pravi upis.
    /// </summary>
    public async Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        var result = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);

        var loaded = DefaultValues(_catalog).ToBuilder();
        foreach (var definition in _catalog.Definitions)
        {
            // Store već proverava vrednosti; ovo štiti od store-a koji to ne radi.
            if (result.Values.TryGetValue(definition.Key, out var value) && definition.ValidateValue(value).IsValid)
            {
                loaded[definition.Key] = value;
            }
        }

        var changes = new List<SettingChange>();
        lock (_writeLock)
        {
            changes.AddRange(Diff(_values, loaded));
            _values = loaded.ToImmutable();
        }

        // Vrednosti su upravo pročitane sa diska, pa ne treba ih ponovo pisati.
        Interlocked.Exchange(ref _isDirty, 0);
        RaiseChanged(changes);
        return result;
    }

    public T GetValue<T>(ISettingDefinition<T> definition)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(definition);
        return (T)GetValueObject(definition);
    }

    public object GetValueObject(ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (!Volatile.Read(ref _values).TryGetValue(definition.Key, out var value))
        {
            throw new ArgumentException($"Podešavanje '{definition.Key}' nije u katalogu.", nameof(definition));
        }

        return value;
    }

    public SettingsApplyResult Apply(IEnumerable<SettingAssignment> assignments)
    {
        ArgumentNullException.ThrowIfNull(assignments);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _isDisposed) != 0, this);

        // Poslednja vrednost pobeđuje ako se isto podešavanje navede više puta.
        var requested = new Dictionary<string, object>(StringComparer.Ordinal);
        var errors = new List<SettingError>();
        foreach (var assignment in assignments)
        {
            ArgumentNullException.ThrowIfNull(assignment, nameof(assignments));

            if (!_catalog.TryGet(assignment.Definition.Key, out var definition))
            {
                throw new ArgumentException(
                    $"Podešavanje '{assignment.Definition.Key}' nije u katalogu.",
                    nameof(assignments));
            }

            requested[definition.Key] = assignment.Value;
        }

        foreach (var (key, value) in requested)
        {
            var definition = _catalog.Find(key)!;
            var validation = definition.ValidateValue(value);
            if (!validation.IsValid)
            {
                errors.Add(new SettingError(definition, validation.Error!));
            }
        }

        if (errors.Count > 0)
        {
            return new SettingsApplyResult(errors);
        }

        var changes = new List<SettingChange>();
        lock (_writeLock)
        {
            var builder = _values.ToBuilder();
            foreach (var (key, value) in requested)
            {
                var current = builder[key];
                if (!current.Equals(value))
                {
                    changes.Add(new SettingChange(_catalog.Find(key)!, current, value));
                    builder[key] = value;
                }
            }

            if (changes.Count == 0)
            {
                return SettingsApplyResult.Success;
            }

            _values = builder.ToImmutable();
        }

        MarkDirty();
        RaiseChanged(changes);
        return SettingsApplyResult.Success;
    }

    /// <summary>
    /// Odmah upisuje podešavanja ako se nešto promenilo od poslednjeg upisa; čeka upis koji je u toku.
    /// Vraća <see langword="true"/> ako je upis obavljen. Greška pri upisu se prosleđuje pozivaocu, a upis se ponavlja kasnije.
    /// </summary>
    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        await _saveGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Interlocked.Exchange(ref _isDirty, 0) == 0)
            {
                return false;
            }

            try
            {
                await _store.SaveAsync(Volatile.Read(ref _values), cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch
            {
                // Promena nije zapisana; sledeći upis (tajmer ili izlazak) mora da je uhvati.
                Interlocked.Exchange(ref _isDirty, 1);
                throw;
            }
        }
        finally
        {
            _saveGate.Release();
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
            await SaveAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Gašenje programa ne sme da padne zbog upisa podešavanja; greška ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFinalSaveFailed(_logger, exception);
        }
    }

    private static ImmutableDictionary<string, object> DefaultValues(SettingsCatalog catalog) =>
        catalog.Definitions.ToImmutableDictionary(
            definition => definition.Key,
            definition => definition.DefaultValue,
            StringComparer.Ordinal);

    private IEnumerable<SettingChange> Diff(
        ImmutableDictionary<string, object> before,
        ImmutableDictionary<string, object>.Builder after)
    {
        foreach (var definition in _catalog.Definitions)
        {
            var oldValue = before[definition.Key];
            var newValue = after[definition.Key];
            if (!oldValue.Equals(newValue))
            {
                yield return new SettingChange(definition, oldValue, newValue);
            }
        }
    }

    private void MarkDirty()
    {
        Interlocked.Exchange(ref _isDirty, 1);
        ScheduleSave(_saveDelay);
    }

    private void ScheduleSave(TimeSpan delay)
    {
        if (Volatile.Read(ref _isDisposed) == 0)
        {
            _timer.Change(delay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnSaveTimer(object? state)
    {
        if (Volatile.Read(ref _isDisposed) == 0)
        {
            _ = SaveFromTimerAsync();
        }
    }

    private async Task SaveFromTimerAsync()
    {
        try
        {
            await SaveAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Tajmer ne sme da obori program; neuspeo upis se ponavlja.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogSaveFailed(_logger, RetryDelay, exception);
            ScheduleSave(RetryDelay);
        }
    }

    private void RaiseChanged(List<SettingChange> changes)
    {
        if (changes.Count == 0 || Changed is not { } handlers)
        {
            return;
        }

        var args = new SettingsChangedEventArgs(changes);
        foreach (var handler in handlers.GetInvocationList().Cast<EventHandler<SettingsChangedEventArgs>>())
        {
            try
            {
                handler(this, args);
            }
#pragma warning disable CA1031 // Slušalac koji baca izuzetak ne sme da spreči ostale ni da poništi primenu.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                LogHandlerFailed(_logger, exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Čuvanje podešavanja nije uspelo; ponovni pokušaj za {Delay}.")]
    private static partial void LogSaveFailed(ILogger logger, TimeSpan delay, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Čuvanje podešavanja pri izlasku nije uspelo.")]
    private static partial void LogFinalSaveFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Slušalac promene podešavanja je bacio izuzetak.")]
    private static partial void LogHandlerFailed(ILogger logger, Exception exception);
}
