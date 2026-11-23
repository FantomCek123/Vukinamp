using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace VukinamP.Infrastructure.Logging;

/// <summary>
/// Fabrika loggera koji pišu u fajl (<see cref="LogFileWriter"/>). Composition root je pravi jednom i daje loggere
/// komponentama (<c>CreateLogger&lt;T&gt;()</c>). Sopstvena je, a ne <c>LoggerFactory</c> iz
/// <c>Microsoft.Extensions.Logging</c>, jer plejeru treba samo jedan izlaz, bez filtera, konfiguracije i DI paketa.
/// </summary>
public sealed class FileLoggerFactory : ILoggerFactory
{
    private readonly FileLoggerOptions _options;
    private readonly TimeProvider _time;
    private readonly LogFileWriter _writer;
    private readonly ConcurrentDictionary<string, ILogger> _loggers = new(StringComparer.Ordinal);

    public FileLoggerFactory(FileLoggerOptions options, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        _options = options;
        _time = timeProvider ?? TimeProvider.System;
        _writer = new LogFileWriter(options, _time);
    }

    /// <summary>Folder logova (za poruke korisniku: "detalji su u logu").</summary>
    public string Directory => _options.Directory;

    /// <summary>Najniži nivo koji se piše.</summary>
    public LogLevel MinimumLevel => _options.MinimumLevel;

    /// <summary>Fajl u koji se trenutno piše; null pre prvog upisa i kad fajl nije dostupan.</summary>
    public string? CurrentFilePath => _writer.CurrentFilePath;

    public ILogger CreateLogger(string categoryName)
    {
        ArgumentNullException.ThrowIfNull(categoryName);
        return _loggers.GetOrAdd(categoryName, name => new FileLogger(name, _writer, _options.MinimumLevel, _time));
    }

    /// <summary>Nije podržano: log ima samo jedan izlaz, fajl.</summary>
    public void AddProvider(ILoggerProvider provider) =>
        throw new NotSupportedException("Fajl log ne podržava dodatne provajdere.");

    /// <summary>Čeka da poruke napisane do sada stignu u fajl (najduže <paramref name="timeout"/>); vraća da li su stigle.</summary>
    public bool Flush(TimeSpan timeout) => _writer.Flush(timeout);

    /// <summary>Upisuje poruke koje čekaju (najduže <paramref name="timeout"/>) i zatvara fajl; za pad programa.</summary>
    public void Close(TimeSpan timeout) => _writer.Close(timeout);

    public void Dispose() => _writer.Dispose();
}
