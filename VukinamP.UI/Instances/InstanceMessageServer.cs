using System.ComponentModel;
using System.IO.Pipes;
using System.Text;
using Microsoft.Extensions.Logging;

namespace VukinamP.UI.Instances;

/// <summary>
/// Prva instanca: sluša na named pipe-u poruke drugih pokretanja ("Open with", dvoklik na fajl, ponovno pokretanje)
/// i predaje izvore obrađivaču na UI niti.
/// </summary>
/// <remarks>
/// <para>
/// Zahtevi koji stignu jedan za drugim spajaju se u jedan (<see cref="BatchWindow"/> od poslednjeg, najviše
/// <see cref="MaxBatchDuration"/>): Explorer za više izabranih fajlova ume da pokrene po jedan proces za svaki, pa bi
/// inače svaki počinjao da svira preko prethodnog. U isti zahtev ulaze i izvori sa komandne linije same prve instance
/// (<see cref="Enqueue"/>).
/// </para>
/// <para>
/// Server kreće odmah posle preuzimanja mutex-a, pre učitavanja sesije, da druga instanca ne čeka. Zahtevi pre nego
/// što glavni prozor postoji čekaju u redu i predaju se kad se postavi obrađivač (<see cref="SetHandler"/>).
/// </para>
/// </remarks>
public sealed partial class InstanceMessageServer : IDisposable
{
    public static readonly TimeSpan BatchWindow = TimeSpan.FromMilliseconds(300);
    public static readonly TimeSpan MaxBatchDuration = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CreateRetryDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);
    private const int ReadBufferChars = 4096;

    private readonly string _pipeName;
    private readonly ILogger _logger;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _batchWindow;
    private readonly TimeSpan _maxBatchDuration;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Lock _lock = new();
    private readonly ITimer _batchTimer;

    private Task? _listening;
    private List<string>? _pending;
    private long _batchStarted;
    private bool _isBatchDue;
    private Action<IReadOnlyList<string>>? _handler;
    private SynchronizationContext? _context;
    private bool _isDisposed;

    /// <param name="batchWindow">Koliko se čeka na sledeći zahtev pre predaje (testovi zadaju svoje).</param>
    /// <param name="maxBatchDuration">Najduže spajanje zahteva od prvog.</param>
    public InstanceMessageServer(
        string pipeName,
        ILogger logger,
        TimeProvider? timeProvider = null,
        TimeSpan? batchWindow = null,
        TimeSpan? maxBatchDuration = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pipeName);
        ArgumentNullException.ThrowIfNull(logger);

        _pipeName = pipeName;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _batchWindow = batchWindow ?? BatchWindow;
        _maxBatchDuration = maxBatchDuration ?? MaxBatchDuration;
        _batchTimer = _timeProvider.CreateTimer(_ => OnBatchDue(), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Počinje da sluša u pozadini.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        _listening ??= Task.Run(() => ListenAsync(_stopping.Token));
    }

    /// <summary>
    /// Dodaje izvore u tekući zahtev (npr. komandna linija prve instance). Prazan spisak je zahtev "izdigni prozor".
    /// </summary>
    public void Enqueue(IReadOnlyList<string> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            var now = _timeProvider.GetTimestamp();
            if (_pending is null)
            {
                _pending = [];
                _batchStarted = now;
                _isBatchDue = false;
            }

            _pending.AddRange(sources);

            // Čeka se još malo na sledeći zahtev, ali ukupno ne duže od najdužeg spajanja.
            var left = _maxBatchDuration - _timeProvider.GetElapsedTime(_batchStarted, now);
            var due = left < _batchWindow ? left : _batchWindow;
            _batchTimer.Change(due > TimeSpan.Zero ? due : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>
    /// Obrađivač zahteva (glavni prozor), pozivan preko <paramref name="context"/> (UI nit; null je nit servera).
    /// Zahtev koji je čekao na obrađivača predaje se odmah.
    /// </summary>
    public void SetHandler(Action<IReadOnlyList<string>> handler, SynchronizationContext? context)
    {
        ArgumentNullException.ThrowIfNull(handler);

        IReadOnlyList<string>? ready;
        lock (_lock)
        {
            _handler = handler;
            _context = context;
            ready = _isBatchDue ? TakePending() : null;
        }

        if (ready is not null)
        {
            Deliver(handler, context, ready);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _handler = null;
            _context = null;
            _pending = null;
        }

        _stopping.Cancel();
        try
        {
            _listening?.Wait(StopTimeout);
        }
        catch (AggregateException)
        {
            // Greška slušanja je već u logu; gašenje ide dalje.
        }

        _batchTimer.Dispose();
        _stopping.Dispose();
    }

    private static void Deliver(Action<IReadOnlyList<string>> handler, SynchronizationContext? context, IReadOnlyList<string> sources)
    {
        if (context is null)
        {
            handler(sources);
            return;
        }

        try
        {
            context.Post(_ => handler(sources), state: null);
        }
        catch (Exception exception) when (exception is InvalidOperationException or InvalidAsynchronousStateException)
        {
            // UI nit je završila (program se gasi); zahtev više nema kome da se preda.
        }
    }

    // Poziva se pod bravom.
    private List<string>? TakePending()
    {
        var pending = _pending;
        _pending = null;
        _isBatchDue = false;
        return pending;
    }

    private void OnBatchDue()
    {
        IReadOnlyList<string>? ready;
        Action<IReadOnlyList<string>>? handler;
        SynchronizationContext? context;
        lock (_lock)
        {
            if (_pending is null)
            {
                return;
            }

            _isBatchDue = true;
            handler = _handler;
            context = _context;

            // Bez obrađivača zahtev čeka u redu (glavni prozor još ne postoji).
            ready = handler is null ? null : TakePending();
        }

        if (handler is not null && ready is not null)
        {
            Deliver(handler, context, ready);
        }
    }

    private async Task ListenAsync(CancellationToken stopping)
    {
        var isCreateFailureLogged = false;
        while (!stopping.IsCancellationRequested)
        {
            NamedPipeServerStream pipe;
            try
            {
                // CurrentUserOnly: pipe je dostupan samo istom korisniku; jedan klijent u isto vreme (ostali čekaju).
                pipe = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ime može da drži drugi proces; druge instance tada ne mogu da predaju fajlove, ali plejer radi.
                if (!isCreateFailureLogged)
                {
                    LogCreateFailed(_logger, _pipeName, exception);
                    isCreateFailureLogged = true;
                }

                if (!await DelayAsync(CreateRetryDelay, stopping).ConfigureAwait(false))
                {
                    return;
                }

                continue;
            }

            await using (pipe.ConfigureAwait(false))
            {
                try
                {
                    await pipe.WaitForConnectionAsync(stopping).ConfigureAwait(false);
                    await ReceiveAsync(pipe, stopping).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stopping.IsCancellationRequested)
                {
                    return;
                }
                catch (IOException exception)
                {
                    LogReceiveFailed(_logger, exception);
                }
            }
        }
    }

    private async Task ReceiveAsync(NamedPipeServerStream pipe, CancellationToken stopping)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        timeout.CancelAfter(ReadTimeout);

        string? message;
        try
        {
            message = await ReadAsync(pipe, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!stopping.IsCancellationRequested)
        {
            LogReadTimedOut(_logger);
            return;
        }

        if (message is null || InstanceMessage.Decode(message) is not { } sources)
        {
            LogInvalidMessage(_logger);
            return;
        }

        LogReceived(_logger, sources.Count);
        Enqueue(sources);
    }

    // Null kad je poruka duža od dozvoljenog.
    private static async Task<string?> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, ReadBufferChars, leaveOpen: true);
        var buffer = new char[ReadBufferChars];
        var text = new StringBuilder();
        int read;
        while ((read = await reader.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (text.Length + read > InstanceMessage.MaxLength)
            {
                return null;
            }

            text.Append(buffer, 0, read);
        }

        return text.ToString();
    }

    private async Task<bool> DelayAsync(TimeSpan delay, CancellationToken stopping)
    {
        try
        {
            await Task.Delay(delay, _timeProvider, stopping).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kanal za druge instance ({PipeName}) ne može da se otvori; fajlovi otvoreni dok program radi neće stići do njega.")]
    private static partial void LogCreateFailed(ILogger logger, string pipeName, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Poruka druge instance nije primljena.")]
    private static partial void LogReceiveFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Druga instanca nije poslala poruku na vreme; poruka je odbačena.")]
    private static partial void LogReadTimedOut(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Poruka druge instance nije u poznatom formatu ili je preduga; odbačena je.")]
    private static partial void LogInvalidMessage(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Druga instanca je predala izvora: {Count}.")]
    private static partial void LogReceived(ILogger logger, int count);
}
