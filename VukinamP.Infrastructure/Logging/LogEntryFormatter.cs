using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace VukinamP.Infrastructure.Logging;

/// <summary>
/// Tekst poruke u fajlu: <c>2026-11-12 14:03:22.123 WRN [12] PlayerController: tekst</c>. Svaka poruka počinje
/// vremenom na početku reda; dodatni redovi poruke i izuzetak (ceo, sa stack trace-om) su uvučeni, pa se poruke lako
/// razdvajaju i pretražuju.
/// </summary>
public static class LogEntryFormatter
{
    public const string TimestampFormat = "yyyy-MM-dd HH:mm:ss.fff";
    public const string ContinuationIndent = "    ";

    /// <summary>Kategorija poruka koje piše sam log (npr. izgubljene poruke).</summary>
    public const string LogCategory = "Log";

    private const char CategorySeparator = '.';
    private const int EstimatedLength = 128;

    private static readonly CompositeFormat LostFormat =
        CompositeFormat.Parse("{0} poruka loga nije upisano (red je bio pun ili fajl loga nije bio dostupan).");

    /// <summary>Poruka kao tekst, bez završnog prelaza u nov red.</summary>
    public static string Format(in LogEntry entry)
    {
        var text = new StringBuilder(EstimatedLength + entry.Message.Length);
        text.Append(entry.Timestamp.ToString(TimestampFormat, CultureInfo.InvariantCulture))
            .Append(' ')
            .Append(GetLevelCode(entry.Level))
            .Append(" [")
            .Append(entry.ThreadId.ToString(CultureInfo.InvariantCulture))
            .Append("] ")
            .Append(GetShortCategory(entry.Category))
            .Append(": ");

        AppendIndented(text, entry.Message);

        if (entry.Exception is { } exception)
        {
            text.Append(Environment.NewLine).Append(ContinuationIndent);
            AppendIndented(text, exception.ToString());
        }

        return text.ToString();
    }

    /// <summary>Poruka o porukama koje nisu upisane (pun red, nedostupan fajl).</summary>
    public static LogEntry CreateLostEntry(long count, DateTimeOffset timestamp) =>
        new(
            timestamp,
            LogLevel.Warning,
            LogCategory,
            Environment.CurrentManagedThreadId,
            string.Format(CultureInfo.InvariantCulture, LostFormat, count),
            Exception: null);

    /// <summary>Tri slova nivoa (<c>INF</c>, <c>WRN</c>…), iste širine, da se kolone poravnaju.</summary>
    public static string GetLevelCode(LogLevel level) => level switch
    {
        LogLevel.Trace => "TRC",
        LogLevel.Debug => "DBG",
        LogLevel.Information => "INF",
        LogLevel.Warning => "WRN",
        LogLevel.Error => "ERR",
        LogLevel.Critical => "CRT",
        _ => "???",
    };

    /// <summary>Ime klase bez namespace-a (<c>VukinamP.Playback.Player.PlayerController</c> → <c>PlayerController</c>).</summary>
    public static string GetShortCategory(string category)
    {
        ArgumentNullException.ThrowIfNull(category);

        // Generičke kategorije (Klasa<VukinamP.X.Y>) se ne seku po tački iz argumenta.
        var genericStart = category.IndexOf('<', StringComparison.Ordinal);
        var searchEnd = genericStart >= 0 ? genericStart : category.Length;
        var separator = searchEnd == 0 ? -1 : category.LastIndexOf(CategorySeparator, searchEnd - 1);
        return separator >= 0 && separator < category.Length - 1 ? category[(separator + 1)..] : category;
    }

    // Redovi teksta odvojeni uvučenim prelazom u nov red; prazni redovi na kraju se izostavljaju.
    private static void AppendIndented(StringBuilder text, string value)
    {
        var trimmed = value.AsSpan().TrimEnd("\r\n");
        var first = true;
        foreach (var line in trimmed.EnumerateLines())
        {
            if (!first)
            {
                text.Append(Environment.NewLine).Append(ContinuationIndent);
            }

            text.Append(line);
            first = false;
        }
    }
}
