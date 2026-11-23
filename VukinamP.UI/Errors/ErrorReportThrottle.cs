namespace VukinamP.UI.Errors;

/// <summary>
/// Ograničava prijavljivanje iste greške: ista greška (tip, poruka i mesto) prijavljuje se najviše jednom u
/// <see cref="Window"/>, a ponavljanja se broje i navode uz sledeće prijavljivanje. Greška u tajmeru koji radi 30 puta
/// u sekundi bi inače napunila log i otvarala poruku za porukom. Bezbedno sa bilo koje niti.
/// </summary>
public sealed class ErrorReportThrottle
{
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromSeconds(30);

    // Koliko različitih grešaka se pamti; posle toga se zaboravljaju one kojima je prozor istekao.
    private const int MaxTracked = 64;

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();

    public ErrorReportThrottle(TimeSpan window)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(window, TimeSpan.Zero);
        Window = window;
    }

    public TimeSpan Window { get; }

    /// <summary>
    /// Da li grešku sa ključem <paramref name="key"/> treba prijaviti sada. Kad treba, <paramref name="suppressed"/>
    /// je broj ponavljanja preskočenih od prethodnog prijavljivanja.
    /// </summary>
    public bool TryReport(string key, DateTimeOffset now, out int suppressed)
    {
        ArgumentNullException.ThrowIfNull(key);

        lock (_lock)
        {
            if (_entries.TryGetValue(key, out var entry) && now - entry.ReportedAt < Window)
            {
                _entries[key] = entry with { Suppressed = entry.Suppressed + 1 };
                suppressed = 0;
                return false;
            }

            suppressed = entry.Suppressed;
            if (_entries.Count >= MaxTracked)
            {
                Forget(now);
            }

            _entries[key] = new Entry(now, 0);
            return true;
        }
    }

    /// <summary>Ključ greške: tip, poruka i stack trace (ista greška sa istog mesta).</summary>
    public static string GetKey(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception.GetType().FullName + "|" + exception.Message + "|" + exception.StackTrace;
    }

    private void Forget(DateTimeOffset now)
    {
        foreach (var key in _entries.Where(pair => now - pair.Value.ReportedAt >= Window).Select(pair => pair.Key).ToList())
        {
            _entries.Remove(key);
        }

        // Sve su skorašnje: zaboravlja se najstarija, da rečnik ne raste bez granice.
        if (_entries.Count >= MaxTracked)
        {
            _entries.Remove(_entries.MinBy(pair => pair.Value.ReportedAt).Key);
        }
    }

    private readonly record struct Entry(DateTimeOffset ReportedAt, int Suppressed);
}
