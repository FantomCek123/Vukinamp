using Microsoft.Extensions.Logging;

namespace VukinamP.Infrastructure.Logging;

/// <summary>
/// Jedna poruka loga, već formatirana na niti pozivaoca (stanje poruke ne sme da se čita kasnije, sa druge niti).
/// </summary>
/// <param name="Timestamp">Lokalno vreme poruke.</param>
/// <param name="Level">Nivo.</param>
/// <param name="Category">Kategorija (puno ime klase koja piše).</param>
/// <param name="ThreadId">Nit pozivaoca (<see cref="Environment.CurrentManagedThreadId"/>).</param>
/// <param name="Message">Tekst poruke.</param>
/// <param name="Exception">Izuzetak, ako ga ima.</param>
public readonly record struct LogEntry(
    DateTimeOffset Timestamp,
    LogLevel Level,
    string Category,
    int ThreadId,
    string Message,
    Exception? Exception);
