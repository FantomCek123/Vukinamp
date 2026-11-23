using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NAudio.Wave;

namespace VukinamP.Audio.Output;

/// <summary>
/// Drži jedan audio izlaz nad istim izvorom (lancem) dok program radi i pravi ga ponovo kad se uređaj promeni:
/// izvučene slušalice, nov podrazumevani uređaj, uređaj koji se pojavi kad ga nije bilo, izbor drugog uređaja.
/// Lanac ostaje isti.
/// </summary>
/// <remarks>
/// <para>
/// Uređaj: izabrani (<see cref="PreferredDeviceId"/>), a dok on nije dostupan podrazumevani Windows uređaj; kad se
/// izabrani ponovo pojavi, izlaz se vraća na njega. Bez izabranog uvek se prati podrazumevani uređaj.
/// </para>
/// <para>
/// Izlaz se pravi ponovo kad stane sam (izvor uvek daje pun blok, pa to znači da je uređaj otkazao), kad se promeni
/// uređaj koji izlaz treba da koristi, ili kad se izabere drugi uređaj. Kad uređaja nema, čeka se obaveštenje o novom
/// uređaju, a pokušava se i pri <see cref="Play"/>. Obaveštenja dolaze u naletima (više uloga, uređaj nestaje pa se
/// pojavljuje), pa se oporavak radi tek kad prođe <see cref="RecoveryDelay"/> bez novih obaveštenja; razlozi iz
/// naleta se sabiraju, a izlaz koji je i dalje na pravom uređaju se ne dira.
/// </para>
/// <para>
/// Stari izlaz se zatvara (i njegova nit čitanja završava) pre nego što nov počne da čita, pa lanac u svakom
/// trenutku čita samo jedna audio nit. Metode su bezbedne sa bilo koje niti.
/// </para>
/// </remarks>
public sealed partial class AudioOutputManager : IDisposable
{
    /// <summary>Koliko se čeka posle poslednjeg obaveštenja o uređaju pre ponovnog otvaranja izlaza.</summary>
    public static readonly TimeSpan RecoveryDelay = TimeSpan.FromMilliseconds(250);

    // Razlozi za proveru izlaza, sabrani do oporavka.
    private const int OutputFailed = 1;
    private const int DefaultDeviceChanged = 2;
    private const int DeviceListChanged = 4;
    private const int PreferenceChanged = 8;

    private readonly IWaveProvider _source;
    private readonly IAudioOutputFactory _factory;
    private readonly ILogger _logger;
    private readonly ITimer _recoveryTimer;
    private readonly Lock _gate = new();

    private volatile IWavePlayer? _output;
    private string? _preferredDeviceId;
    private bool _isOnPreferred;
    private bool _isFallbackLogged;
    private bool _wantsPlaying;
    private volatile bool _isDisposed;
    private int _pendingReasons;
    private long _recoveryCount;

    /// <param name="source">Lanac koji izlaz čita; deli se između uzastopnih izlaza.</param>
    /// <param name="factory">Pravi izlaz i javlja promene uređaja.</param>
    /// <param name="timeProvider">Za odloženi oporavak (u testovima lažni).</param>
    /// <param name="logger">Log za otkaze i oporavak uređaja.</param>
    /// <param name="preferredDeviceId">Izabrani uređaj; null (ili prazno) je podrazumevani Windows uređaj.</param>
    public AudioOutputManager(
        IWaveProvider source,
        IAudioOutputFactory factory,
        TimeProvider timeProvider,
        ILogger<AudioOutputManager>? logger = null,
        string? preferredDeviceId = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _source = source;
        _factory = factory;
        _logger = logger ?? NullLogger<AudioOutputManager>.Instance;
        _preferredDeviceId = Normalize(preferredDeviceId);
        _recoveryTimer = timeProvider.CreateTimer(_ => Recover(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        lock (_gate)
        {
            TryCreateOutput();
        }

        _factory.DeviceChanged += OnDeviceChanged;
    }

    public AudioOutputState State
    {
        get
        {
            lock (_gate)
            {
                return _output?.PlaybackState switch
                {
                    null => AudioOutputState.NoDevice,
                    PlaybackState.Playing => AudioOutputState.Playing,
                    PlaybackState.Paused => AudioOutputState.Paused,
                    _ => AudioOutputState.Stopped,
                };
            }
        }
    }

    /// <summary>Koliko puta je izlaz ponovo napravljen posle otkaza ili promene uređaja.</summary>
    public long RecoveryCount => Interlocked.Read(ref _recoveryCount);

    /// <summary>
    /// Izabrani uređaj (null je podrazumevani Windows uređaj). Promena važi posle <see cref="RecoveryDelay"/>: izlaz
    /// se pravi ponovo na novom uređaju, a zvuk nastavlja.
    /// </summary>
    public string? PreferredDeviceId
    {
        get
        {
            lock (_gate)
            {
                return _preferredDeviceId;
            }
        }

        set
        {
            var deviceId = Normalize(value);
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);

                if (string.Equals(deviceId, _preferredDeviceId, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _preferredDeviceId = deviceId;
                _isFallbackLogged = false;
            }

            ScheduleRecovery(PreferenceChanged);
        }
    }

    /// <summary>Izabrani uređaj nije dostupan, pa izlaz radi na podrazumevanom (ili ga nema).</summary>
    public bool IsUsingFallbackDevice
    {
        get
        {
            lock (_gate)
            {
                return _preferredDeviceId is not null && !_isOnPreferred;
            }
        }
    }

    /// <summary>Pušta zvuk. Ako izlaza nema, odmah pokušava da ga napravi; zahtev važi i za izlaz napravljen kasnije.</summary>
    public void Play()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            _wantsPlaying = true;
            if (_output is null && !TryCreateOutput())
            {
                return;
            }

            StartOutput();
        }
    }

    /// <summary>Pauzira izlaz (zvuk ne teče, lanac se ne čita).</summary>
    public void Pause()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            _wantsPlaying = false;
            if (_output is { PlaybackState: PlaybackState.Playing } output)
            {
                output.Pause();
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
            _factory.DeviceChanged -= OnDeviceChanged;
            CloseOutput();
        }

        _recoveryTimer.Dispose();
    }

    private static string? Normalize(string? deviceId) => string.IsNullOrWhiteSpace(deviceId) ? null : deviceId;

    private void OnDeviceChanged(object? sender, AudioDeviceChangedEventArgs e) =>
        ScheduleRecovery(e.Kind == AudioDeviceChangeKind.DefaultDeviceChanged ? DefaultDeviceChanged : DeviceListChanged);

    private void OnOutputStopped(object? sender, StoppedEventArgs e)
    {
        // Poruka starog izlaza ili namerno zatvaranje.
        if (!ReferenceEquals(sender, _output))
        {
            return;
        }

        LogOutputStopped(_logger, e.Exception);
        ScheduleRecovery(OutputFailed);
    }

    // Bez brave: zove se i sa niti izlaza dok je zatvaranje izlaza (pod bravom) čeka da završi, i sa niti Windows
    // audio servisa, koja ne sme da čeka.
    private void ScheduleRecovery(int reason)
    {
        if (_isDisposed)
        {
            return;
        }

        Interlocked.Or(ref _pendingReasons, reason);
        try
        {
            _recoveryTimer.Change(RecoveryDelay, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
            // Zatvaranje je stiglo između provere i zakazivanja.
        }
    }

    private void Recover()
    {
        var reasons = Interlocked.Exchange(ref _pendingReasons, 0);
        lock (_gate)
        {
            if (_isDisposed || !NeedsNewOutput(reasons))
            {
                return;
            }

            CloseOutput();
            if (!TryCreateOutput())
            {
                return;
            }

            Interlocked.Increment(ref _recoveryCount);
            LogOutputRecreated(_logger);

            if (_wantsPlaying)
            {
                StartOutput();
            }
        }
    }

    // Poziva se samo dok se drži _gate. Izlaz koji je i dalje na pravom uređaju se ne pravi ponovo (bez prekida zvuka).
    private bool NeedsNewOutput(int reasons)
    {
        if (_output is null || (reasons & (OutputFailed | PreferenceChanged)) != 0)
        {
            return true;
        }

        var preferred = _preferredDeviceId;
        if (preferred is null)
        {
            return (reasons & DefaultDeviceChanged) != 0;
        }

        if (_isOnPreferred)
        {
            // Izabrani uređaj je nestao dok izlaz stoji (pauza): izlaz to ne javlja sam.
            return (reasons & DeviceListChanged) != 0 && !_factory.IsDeviceAvailable(preferred);
        }

        // Na podrazumevanom dok izabrani nije dostupan: prati se podrazumevani, a čeka se povratak izabranog.
        return (reasons & DefaultDeviceChanged) != 0
            || ((reasons & DeviceListChanged) != 0 && _factory.IsDeviceAvailable(preferred));
    }

    // Poziva se samo dok se drži _gate. Prvo izabrani uređaj, pa podrazumevani.
    private bool TryCreateOutput()
    {
        var preferred = _preferredDeviceId;
        Exception? failure;
        if (preferred is not null)
        {
            if (TryOpen(preferred, out failure))
            {
                if (_isFallbackLogged)
                {
                    LogReturnedToPreferred(_logger, preferred);
                }

                _isOnPreferred = true;
                _isFallbackLogged = false;
                return true;
            }

            if (!_isFallbackLogged)
            {
                LogPreferredUnavailable(_logger, preferred, failure);
                _isFallbackLogged = true;
            }
        }

        _isOnPreferred = false;
        if (TryOpen(deviceId: null, out failure))
        {
            return true;
        }

        LogNoOutput(_logger, failure);
        return false;
    }

    // Poziva se samo dok se drži _gate.
    private bool TryOpen(string? deviceId, out Exception? failure)
    {
        IWavePlayer? output = null;
        try
        {
            output = _factory.Create(deviceId);
            output.Init(_source);
            output.PlaybackStopped += OnOutputStopped;
            _output = output;
            failure = null;
            return true;
        }
        catch (Exception exception) when (exception is AudioOutputException or COMException or ArgumentException or InvalidOperationException)
        {
            output?.Dispose();
            _output = null;
            failure = exception;
            return false;
        }
    }

    // Poziva se samo dok se drži _gate.
    private void StartOutput()
    {
        var output = _output;
        if (output is null || output.PlaybackState == PlaybackState.Playing)
        {
            return;
        }

        try
        {
            output.Play();
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
            // Uređaj je otkazao baš sada: izlaz se pravi ponovo, a zahtev za puštanje ostaje.
            LogOutputStopped(_logger, exception);
            ScheduleRecovery(OutputFailed);
        }
    }

    // Poziva se samo dok se drži _gate.
    private void CloseOutput()
    {
        var output = _output;
        if (output is null)
        {
            return;
        }

        // Prvo se izlaz "zaboravi" i odjavi: zatvaranje javlja PlaybackStopped, a to nije otkaz uređaja.
        _output = null;
        output.PlaybackStopped -= OnOutputStopped;

        try
        {
            // Čeka da nit izlaza prestane da čita lanac.
            output.Dispose();
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
            // Uređaj koji je nestao ne može uredno da se zatvori; nov izlaz ga ionako zamenjuje.
            LogCloseFailed(_logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audio izlaz je stao (uređaj je otkazao ili je promenjen); pravi se ponovo.")]
    private static partial void LogOutputStopped(ILogger logger, Exception? exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Audio izlaz je ponovo otvoren.")]
    private static partial void LogOutputRecreated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audio izlaz ne može da se otvori; čeka se uređaj.")]
    private static partial void LogNoOutput(ILogger logger, Exception? exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Izabrani audio uređaj ({DeviceId}) nije dostupan; zvuk ide na podrazumevani uređaj dok se ne vrati.")]
    private static partial void LogPreferredUnavailable(ILogger logger, string deviceId, Exception? exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Izabrani audio uređaj ({DeviceId}) je ponovo dostupan; zvuk se vraća na njega.")]
    private static partial void LogReturnedToPreferred(ILogger logger, string deviceId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Stari audio izlaz nije mogao uredno da se zatvori.")]
    private static partial void LogCloseFailed(ILogger logger, Exception exception);
}
