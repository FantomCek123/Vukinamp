using Microsoft.Extensions.Logging;

namespace VukinamP.UI.Errors;

/// <summary>
/// Poslednja linija odbrane od neočekivanih grešaka: svaka ide u log, a korisnik dobija razumljivu poruku umesto
/// pada bez objašnjenja.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Greška na UI niti (klik, tajmer, nastavak <c>async void</c> metode): log i poruka, a program radi dalje.
/// Ista greška se prijavljuje najviše jednom u 30 s (<see cref="ErrorReportThrottle"/>), a dok je poruka otvorena,
/// nove greške idu samo u log.</item>
/// <item>Greška na drugoj niti, koju niko nije uhvatio: .NET posle nje gasi program. Pre toga se upisuje log, pokušava
/// se čuvanje sesije (<see cref="SaveSession"/>) i prikazuje poruka.</item>
/// <item>Neposmatran izuzetak zadatka (<see cref="TaskScheduler.UnobservedTaskException"/>): samo upozorenje u logu.</item>
/// </list>
/// </remarks>
internal sealed partial class UnhandledErrorHandler
{
    private readonly ILogger _logger;
    private readonly Action<TimeSpan> _closeLog;
    private readonly string? _logsDirectory;
    private readonly TimeProvider _time;
    private readonly ErrorReportThrottle _throttle = new(ErrorReportThrottle.DefaultWindow);

    // Koliko se najviše čeka čuvanje sesije i upis loga kad program pada.
    private static readonly TimeSpan FatalSaveTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan FatalLogTimeout = TimeSpan.FromSeconds(2);

    private volatile Func<TimeSpan, bool>? _saveSession;
    private bool _isShowing;
    private int _fatalReported;

    /// <param name="closeLog">Upisuje poruke koje čekaju i zatvara log (pre gašenja programa).</param>
    /// <param name="logsDirectory">Folder logova za poruku korisniku.</param>
    public UnhandledErrorHandler(ILogger logger, Action<TimeSpan> closeLog, string? logsDirectory, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(closeLog);

        _logger = logger;
        _closeLog = closeLog;
        _logsDirectory = logsDirectory;
        _time = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Čuvanje sesije pre pada (najduže zadato vreme); vraća da li je uspelo. Zadaje se kad postoji šta da se čuva.
    /// </summary>
    public Func<TimeSpan, bool>? SaveSession
    {
        get => _saveSession;
        set => _saveSession = value;
    }

    /// <summary>Uključuje obradu; poziva se pre pravljenja prvog prozora.</summary>
    public void Install()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += OnThreadException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    public void Uninstall()
    {
        Application.ThreadException -= OnThreadException;
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }

    /// <summary>
    /// Greška zbog koje program ne može dalje (pri pokretanju ili iz petlje poruka): log, poruka korisniku, log se
    /// zatvara. Sesija se ovde ne čuva: pri pokretanju još nema šta da se čuva, a posle petlje poruka gašenje je već čuva.
    /// </summary>
    public void ReportFatal(Exception exception, bool isStartup)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (Interlocked.Exchange(ref _fatalReported, 1) == 1)
        {
            return;
        }

        if (isStartup)
        {
            LogStartupFailed(_logger, exception);
        }
        else
        {
            LogFatal(_logger, exception);
        }

        _closeLog(FatalLogTimeout);
        UserMessages.ShowError(
            owner: null,
            isStartup ? ErrorText.StartupFailed(exception, _logsDirectory) : ErrorText.Fatal(exception, sessionSaved: false, _logsDirectory));
    }

    private void OnThreadException(object? sender, ThreadExceptionEventArgs e)
    {
        var exception = e.Exception;
        if (!_throttle.TryReport(ErrorReportThrottle.GetKey(exception), _time.GetUtcNow(), out var suppressed))
        {
            return;
        }

        LogUnexpected(_logger, suppressed, exception);

        if (_isShowing)
        {
            return;
        }

        _isShowing = true;
        try
        {
            UserMessages.ShowError(Form.ActiveForm, ErrorText.Unexpected(exception, _logsDirectory));
        }
        finally
        {
            _isShowing = false;
        }
    }

    private void OnUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception ?? new InvalidOperationException(e.ExceptionObject?.ToString());
        if (!e.IsTerminating)
        {
            LogUnexpected(_logger, 0, exception);
            return;
        }

        if (Interlocked.Exchange(ref _fatalReported, 1) == 1)
        {
            return;
        }

        LogFatal(_logger, exception);
        var saved = TrySaveSession();
        _closeLog(FatalLogTimeout);

        try
        {
            UserMessages.ShowError(owner: null, ErrorText.Fatal(exception, saved, _logsDirectory));
        }
#pragma warning disable CA1031 // Program se ionako gasi; poruka ne sme da sakrije pravi uzrok.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogUnobservedTask(_logger, e.Exception);
        e.SetObserved();
    }

    private bool TrySaveSession()
    {
        if (_saveSession is not { } save)
        {
            return false;
        }

        try
        {
            return save(FatalSaveTimeout);
        }
#pragma warning disable CA1031 // Čuvanje pri padu je pokušaj; neuspeh ide u log, a važi poslednji periodični upis.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFatalSaveFailed(_logger, exception);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Neočekivana greška; program radi dalje (ista greška preskočena još {Suppressed} puta).")]
    private static partial void LogUnexpected(ILogger logger, int suppressed, Exception exception);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Neočekivana greška; program se gasi.")]
    private static partial void LogFatal(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Program nije mogao da se pokrene.")]
    private static partial void LogStartupFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Izuzetak zadatka koji niko nije sačekao.")]
    private static partial void LogUnobservedTask(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Čuvanje sesije pri padu nije uspelo.")]
    private static partial void LogFatalSaveFailed(ILogger logger, Exception exception);
}
