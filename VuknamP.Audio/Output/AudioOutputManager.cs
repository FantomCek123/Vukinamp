using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NAudio.Wave;

namespace VuknamP.Audio.Output;

/// <summary>
/// Drži jedan audio izlaz nad istim izvorom (lancem) dok program radi i pravi ga ponovo kad se uređaj promeni:
/// izvučene slušalice, nov podrazumevani uređaj, uređaj koji se pojavi kad ga nije bilo. Lanac ostaje isti.
/// </summary>
/// <remarks>
/// <para>
/// Izlaz se pravi ponovo kad stane sam (izvor uvek daje pun blok, pa to znači da je uređaj otkazao) ili kad Windows
/// promeni podrazumevani uređaj. Kad uređaja nema, čeka se obaveštenje o novom uređaju, a pokušava se i pri
/// <see cref="Play"/>. Obaveštenja dolaze u naletima (više uloga, uređaj nestaje pa se pojavljuje), pa se oporavak
/// radi tek kad prođe <see cref="RecoveryDelay"/> bez novih obaveštenja.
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

    private readonly IWaveProvider _source;
    private readonly IAudioOutputFactory _factory;
    private readonly ILogger _logger;
    private readonly ITimer _recoveryTimer;
    private readonly Lock _gate = new();

    private volatile IWavePlayer? _output;
    private bool _wantsPlaying;
    private volatile bool _isDisposed;
    private long _recoveryCount;

    /// <param name="source">Lanac koji izlaz čita; deli se između uzastopnih izlaza.</param>
    /// <param name="factory">Pravi izlaz i javlja promene uređaja.</param>
    /// <param name="timeProvider">Za odloženi oporavak (u testovima lažni).</param>
    /// <param name="logger">Log za otkaze i oporavak uređaja.</param>
    public AudioOutputManager(
        IWaveProvider source,
        IAudioOutputFactory factory,
        TimeProvider timeProvider,
        ILogger<AudioOutputManager>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _source = source;
        _factory = factory;
        _logger = logger ?? NullLogger<AudioOutputManager>.Instance;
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

    private void OnDeviceChanged(object? sender, AudioDeviceChangedEventArgs e)
    {
        // Promena spiska uređaja je važna samo dok izlaza nema; podrazumevani uređaj se uvek prati.
        if (e.Kind == AudioDeviceChangeKind.DefaultDeviceChanged || _output is null)
        {
            ScheduleRecovery();
        }
    }

    private void OnOutputStopped(object? sender, StoppedEventArgs e)
    {
        // Poruka starog izlaza ili namerno zatvaranje.
        if (!ReferenceEquals(sender, _output))
        {
            return;
        }

        LogOutputStopped(_logger, e.Exception);
        ScheduleRecovery();
    }

    // Bez brave: zove se i sa niti izlaza dok je zatvaranje izlaza (pod bravom) čeka da završi.
    private void ScheduleRecovery()
    {
        if (_isDisposed)
        {
            return;
        }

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
        lock (_gate)
        {
            if (_isDisposed)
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

    // Poziva se samo dok se drži _gate.
    private bool TryCreateOutput()
    {
        IWavePlayer? output = null;
        try
        {
            output = _factory.Create();
            output.Init(_source);
            output.PlaybackStopped += OnOutputStopped;
            _output = output;
            return true;
        }
        catch (Exception exception) when (exception is AudioOutputException or COMException or ArgumentException or InvalidOperationException)
        {
            output?.Dispose();
            _output = null;
            LogNoOutput(_logger, exception);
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
            ScheduleRecovery();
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Audio izlaz je ponovo otvoren na trenutnom uređaju.")]
    private static partial void LogOutputRecreated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audio izlaz ne može da se otvori; čeka se uređaj.")]
    private static partial void LogNoOutput(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Stari audio izlaz nije mogao uredno da se zatvori.")]
    private static partial void LogCloseFailed(ILogger logger, Exception exception);
}
