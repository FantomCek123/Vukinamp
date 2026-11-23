using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Sources.Processes;
using VukinamP.Sources.Tools;

namespace VukinamP.Sources.YtDlp;

/// <summary>
/// Pokreće yt-dlp sa zadatim argumentima i vraća njegov standardni izlaz (JSON uz <c>-J</c>). Pre prvog pokretanja
/// obezbeđuje yt-dlp i Deno (<see cref="ExternalToolManager"/>). Odeljak 7:
/// <list type="bullet">
/// <item>najviše <see cref="YtDlpOptions.ConcurrentProcesses"/> procesa istovremeno;</item>
/// <item><c>yt-dlp -U</c> u pozadini najviše jednom dnevno, i odmah posle greške koja znači zastareo yt-dlp (403,
/// extractor), uz jedan ponovni pokušaj; ažuriranje radi samo, dok nijedan proces ne radi (menja <c>yt-dlp.exe</c>);</item>
/// <item>prolazne greške se ponavljaju 1–2 puta, trajne i "nisi bot" se odmah javljaju (<see cref="YtDlpException"/>).</item>
/// </list>
/// Svi podaci yt-dlp-a i Deno-a (keš) su u folderu alata, pa prenosivi režim ne piše po profilu korisnika.
/// </summary>
public sealed partial class YtDlpRunner : IYtDlp, IDisposable
{
    /// <summary>Fajl sa vremenom poslednje provere ažuriranja, u folderu alata.</summary>
    public const string UpdateStampFileName = "yt-dlp.updated";

    /// <summary>Keš yt-dlp-a (podaci za dešifrovanje potpisa i slično), u folderu alata.</summary>
    public const string CacheFolderName = "yt-dlp-cache";

    /// <summary>Keš Deno-a, u folderu alata.</summary>
    public const string DenoCacheFolderName = "deno-cache";

    /// <summary>Izlazni kod yt-dlp-a kad je ažuriranje urađeno, a program treba ponovo pokrenuti (svaki proces je nov).</summary>
    public const int UpdatedRestartExitCode = 100;

    private readonly ExternalToolManager _tools;
    private readonly IProcessRunner _runner;
    private readonly YtDlpOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly ProcessGate _gate;
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _shutdown = new();
    private readonly string _stampPath;

    private Task<bool>? _update;
    private int _updateGeneration;
    private bool _stampLoaded;
    private DateTimeOffset? _lastUpdate;
    private DateTimeOffset _nextScheduledAttempt = DateTimeOffset.MinValue;
    private DateTimeOffset? _lastForcedUpdate;

    public YtDlpRunner(
        ExternalToolManager tools,
        IProcessRunner runner,
        YtDlpOptions? options = null,
        TimeProvider? timeProvider = null,
        ILogger<YtDlpRunner>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(tools);
        ArgumentNullException.ThrowIfNull(runner);

        _tools = tools;
        _runner = runner;
        _options = options ?? YtDlpOptions.Default;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _gate = new ProcessGate(_options.ConcurrentProcesses);
        _stampPath = Path.Combine(tools.ToolsDirectory, UpdateStampFileName);
    }

    /// <summary>
    /// Pokreće yt-dlp i vraća standardni izlaz. <paramref name="timeout"/> važi za jedno pokretanje (ponovni pokušaji
    /// imaju svoje). Neuspeh je <see cref="YtDlpException"/> sa vrstom greške; prekid je <see cref="OperationCanceledException"/>.
    /// </summary>
    public Task<string> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken = default)
        => RunAsync(arguments, timeout, outputLine: null, cancellationToken);

    /// <inheritdoc cref="RunAsync(IReadOnlyList{string}, TimeSpan, CancellationToken)"/>
    /// <param name="outputLine">Dobija svaki red standardnog izlaza čim stigne (napredak skidanja).</param>
    public async Task<string> RunAsync(
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        Action<string>? outputLine,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        ObjectDisposedException.ThrowIf(_shutdown.IsCancellationRequested, this);

        var tools = await EnsureToolsAsync(cancellationToken).ConfigureAwait(false);
        StartScheduledUpdateIfDue();

        var retries = 0;
        var updateTried = false;
        while (true)
        {
            var generation = Volatile.Read(ref _updateGeneration);
            var result = await RunOnceAsync(tools, arguments, timeout, outputLine, cancellationToken).ConfigureAwait(false);
            if (result.Succeeded)
            {
                return result.StandardOutput;
            }

            var error = YtDlpErrorClassifier.Classify(result);
            LogRunFailed(_logger, error.Kind, error.Message);

            if (error.Kind == YtDlpErrorKind.Outdated && !updateTried)
            {
                updateTried = true;

                // Ako je neko drugi ažurirao dok je ovo radilo, dovoljno je samo ponoviti.
                if (Volatile.Read(ref _updateGeneration) != generation
                    || await UpdateAsync(forced: true, cancellationToken).ConfigureAwait(false))
                {
                    tools = await EnsureToolsAsync(cancellationToken).ConfigureAwait(false);
                    continue;
                }
            }
            else if (error.Kind == YtDlpErrorKind.Transient && retries < _options.TransientRetryCount)
            {
                retries++;
                await Task.Delay(_options.TransientRetryDelay * retries, _timeProvider, cancellationToken).ConfigureAwait(false);
                continue;
            }

            throw new YtDlpException(error.Kind, $"yt-dlp: {error.Message}");
        }
    }

    /// <summary>
    /// Ažurira yt-dlp odmah (ili se priključuje ažuriranju u toku). Vraća da li je ažuriranje uspelo. Ažuriranje zbog
    /// greške (<paramref name="forced"/>) se preskače ako je takvo bilo pre manje od <see cref="YtDlpOptions.ForcedUpdateCooldown"/>.
    /// </summary>
    public Task<bool> UpdateAsync(bool forced, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_shutdown.IsCancellationRequested, this);

        Task<bool> update;
        lock (_lock)
        {
            if (_update is { IsCompleted: false } running)
            {
                update = running;
            }
            else
            {
                var now = _timeProvider.GetUtcNow();
                if (forced && _lastForcedUpdate is { } last && now - last < _options.ForcedUpdateCooldown)
                {
                    LogForcedUpdateSkipped(_logger);
                    return Task.FromResult(false);
                }

                if (forced)
                {
                    _lastForcedUpdate = now;
                }

                update = StartUpdate();
            }
        }

        return update.WaitAsync(cancellationToken);
    }

    /// <summary>Čeka da se završi ažuriranje u pozadini, ako je u toku (testovi i gašenje).</summary>
    public Task WhenUpdateIdleAsync()
    {
        lock (_lock)
        {
            return _update ?? Task.CompletedTask;
        }
    }

    public void Dispose()
    {
        if (_shutdown.IsCancellationRequested)
        {
            return;
        }

        // Kapija se ne zatvara: posao koji se upravo završava još oslobađa svoje mesto (SemaphoreSlim bez
        // WaitHandle-a nema šta da oslobodi).
        _shutdown.Cancel();
        _shutdown.Dispose();
    }

    private async Task<(string YtDlp, string Deno)> EnsureToolsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var ytDlp = _tools.EnsureInstalledAsync(ExternalTools.YtDlp, cancellationToken);
            var deno = _tools.EnsureInstalledAsync(ExternalTools.Deno, cancellationToken);
            return (await ytDlp.ConfigureAwait(false), await deno.ConfigureAwait(false));
        }
        catch (ToolInstallException exception)
        {
            throw new YtDlpException(YtDlpErrorKind.ToolUnavailable, exception.Message, exception);
        }
    }

    private async Task<ProcessRunResult> RunOnceAsync(
        (string YtDlp, string Deno) tools,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        Action<string>? outputLine,
        CancellationToken cancellationToken)
    {
        var request = new ProcessRunRequest(tools.YtDlp, BuildArguments(tools.Deno, arguments))
        {
            Timeout = timeout,
            Environment = CreateEnvironment(),
            WorkingDirectory = _tools.ToolsDirectory,
            StandardOutputLine = outputLine,
        };

        using (await _gate.EnterSharedAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                return await _runner.RunAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (ProcessStartException exception)
            {
                // Program je možda obrisan ili oštećen; sledeći poziv ga proverava i po potrebi preuzima ponovo.
                _tools.Invalidate(ExternalTools.YtDlp);
                throw new YtDlpException(YtDlpErrorKind.ToolUnavailable, exception.Message, exception);
            }
        }
    }

    private List<string> BuildArguments(string denoPath, IReadOnlyList<string> arguments)
    {
        return
        [
            // Korisnikova konfiguracija yt-dlp-a (ako je ima) ne sme da menja izlaz koji program čita.
            "--ignore-config",
            "--cache-dir", Path.Combine(_tools.ToolsDirectory, CacheFolderName),
            "--js-runtimes", "deno:" + denoPath,
            .. arguments,
        ];
    }

    private Dictionary<string, string> CreateEnvironment() => new(StringComparer.OrdinalIgnoreCase)
    {
        // yt-dlp je Python program: UTF-8 izlaz bez obzira na kodnu stranu Windowsa.
        ["PYTHONUTF8"] = "1",
        ["PYTHONIOENCODING"] = "utf-8",
        ["DENO_DIR"] = Path.Combine(_tools.ToolsDirectory, DenoCacheFolderName),
        ["DENO_NO_UPDATE_CHECK"] = "1",
    };

    private void StartScheduledUpdateIfDue()
    {
        lock (_lock)
        {
            if (!_stampLoaded)
            {
                _lastUpdate = YtDlpUpdateStamp.Read(_stampPath, _tools.GetPath(ExternalTools.YtDlp));
                _stampLoaded = true;
            }

            var now = _timeProvider.GetUtcNow();
            if (_update is { IsCompleted: false }
                || (_lastUpdate is { } last && now - last < _options.UpdateInterval)
                || now < _nextScheduledAttempt)
            {
                return;
            }

            LogScheduledUpdate(_logger);
            StartUpdate();
        }
    }

    // Poziva se pod _lock.
    private Task<bool> StartUpdate()
    {
        var token = _shutdown.Token;
        _update = Task.Run(() => RunUpdateAsync(token), CancellationToken.None);
        return _update;
    }

    private async Task<bool> RunUpdateAsync(CancellationToken cancellationToken)
    {
        var path = _tools.GetPath(ExternalTools.YtDlp);
        if (!File.Exists(path))
        {
            return false;
        }

        var request = new ProcessRunRequest(path, ["--ignore-config", "-U"])
        {
            Timeout = _options.UpdateTimeout,
            Environment = CreateEnvironment(),
            WorkingDirectory = _tools.ToolsDirectory,
        };

        ProcessRunResult? result = null;
        try
        {
            using (await _gate.EnterExclusiveAsync(cancellationToken).ConfigureAwait(false))
            {
                result = await _runner.RunAsync(request, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (ProcessStartException exception)
        {
            LogUpdateFailed(_logger, exception.Message);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (ObjectDisposedException)
        {
            // Gašenje programa dok je ažuriranje čekalo.
            return false;
        }

        var succeeded = result is { TimedOut: false, ExitCode: 0 or UpdatedRestartExitCode };
        var now = _timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (succeeded)
            {
                _lastUpdate = now;
                _updateGeneration++;
            }
            else
            {
                _nextScheduledAttempt = now + _options.FailedUpdateRetryInterval;
            }
        }

        if (succeeded)
        {
            LogUpdated(_logger, result!.StandardOutput);
            TryWriteStamp(now);
        }
        else if (result is not null)
        {
            LogUpdateFailed(_logger, result.TimedOut ? "isteklo vreme" : $"izlazni kod {result.ExitCode}: {LastLine(result.StandardError)}");
        }

        // Novi (ili neuspešno zamenjen) program se ponovo proverava pre sledećeg pokretanja.
        _tools.Invalidate(ExternalTools.YtDlp);
        return succeeded;
    }

    private void TryWriteStamp(DateTimeOffset time)
    {
        try
        {
            YtDlpUpdateStamp.Write(_stampPath, time);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogStampWriteFailed(_logger, exception);
        }
    }

    private static string LastLine(string text)
        => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? string.Empty;

    [LoggerMessage(Level = LogLevel.Information, Message = "yt-dlp nije uspeo ({Kind}): {Message}")]
    private static partial void LogRunFailed(ILogger logger, YtDlpErrorKind kind, string message);

    [LoggerMessage(Level = LogLevel.Information, Message = "Redovna provera ažuriranja yt-dlp-a.")]
    private static partial void LogScheduledUpdate(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Ažuriranje yt-dlp-a zbog greške se preskače: nedavno je već urađeno.")]
    private static partial void LogForcedUpdateSkipped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Ažuriranje yt-dlp-a: {Message}")]
    private static partial void LogUpdated(ILogger logger, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ažuriranje yt-dlp-a nije uspelo: {Reason}")]
    private static partial void LogUpdateFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Vreme ažuriranja yt-dlp-a nije upisano.")]
    private static partial void LogStampWriteFailed(ILogger logger, Exception exception);
}
