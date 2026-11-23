using Microsoft.Extensions.Logging;

namespace VukinamP.Infrastructure.Logging;

/// <summary>Logger jedne kategorije; poruku formatira na niti pozivaoca i predaje je <see cref="LogFileWriter"/>-u.</summary>
internal sealed class FileLogger(string category, LogFileWriter writer, LogLevel minimumLevel, TimeProvider timeProvider) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= minimumLevel;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        if (!IsEnabled(logLevel))
        {
            return;
        }

        var message = formatter(state, exception) ?? string.Empty;
        writer.Write(new LogEntry(timeProvider.GetLocalNow(), logLevel, category, Environment.CurrentManagedThreadId, message, exception));
    }
}
