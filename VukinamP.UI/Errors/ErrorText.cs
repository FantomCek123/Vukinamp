using System.Globalization;
using System.Text;

namespace VukinamP.UI.Errors;

/// <summary>
/// Tekst poruka o neočekivanim greškama (na engleskom, kao sav tekst koji korisnik vidi). Svaka kaže šta se desilo,
/// šta plejer radi dalje i gde je log sa detaljima; stack trace ide samo u log.
/// </summary>
public static class ErrorText
{
    private static readonly CompositeFormat UnexpectedFormat = CompositeFormat.Parse("Something went wrong: {0}");
    private static readonly CompositeFormat FatalFormat = CompositeFormat.Parse("VukinamP has to close because of an unexpected error: {0}");
    private static readonly CompositeFormat StartupFormat = CompositeFormat.Parse("VukinamP could not start: {0}");

    private static readonly CompositeFormat FailuresFormat = CompositeFormat.Parse(
        "Playback paused: {0} tracks in a row could not be played. Check that the files still exist "
        + "(and the internet connection, for YouTube tracks), then press Play.");

    private const string FailureReasonsHintText = "The reason for each track was written to the log:";
    private const string KeepsRunningText = "VukinamP will keep running.";
    private const string SessionSavedText = "Your playlists and the session were saved.";
    private const string SessionNotSavedText = "The last saved session will be restored on the next start.";
    private const string LogHintText = "Details were written to the log:";
    private static readonly string ParagraphBreak = Environment.NewLine + Environment.NewLine;

    /// <summary>Greška posle koje plejer nastavlja da radi (npr. greška u obradi klika).</summary>
    public static string Unexpected(Exception exception, string? logsDirectory) =>
        string.Format(CultureInfo.CurrentCulture, UnexpectedFormat, GetReason(exception))
        + ParagraphBreak + KeepsRunningText
        + LogHint(logsDirectory);

    /// <summary>Greška posle koje program mora da se zatvori.</summary>
    /// <param name="sessionSaved">Da li je sesija upravo sačuvana (inače se vraća poslednji periodični upis).</param>
    public static string Fatal(Exception exception, bool sessionSaved, string? logsDirectory) =>
        string.Format(CultureInfo.CurrentCulture, FatalFormat, GetReason(exception))
        + ParagraphBreak + (sessionSaved ? SessionSavedText : SessionNotSavedText)
        + LogHint(logsDirectory);

    /// <summary>Program nije mogao da se pokrene.</summary>
    public static string StartupFailed(Exception exception, string? logsDirectory) =>
        string.Format(CultureInfo.CurrentCulture, StartupFormat, GetReason(exception))
        + LogHint(logsDirectory);

    /// <summary>Plejer je pauzirao posle <paramref name="failureCount"/> neuspelih pesama zaredom (odeljak 2, "Neuspele pesme").</summary>
    public static string PausedAfterFailures(int failureCount, string? logsDirectory) =>
        string.Format(CultureInfo.CurrentCulture, FailuresFormat, failureCount)
        + LogHint(logsDirectory, FailureReasonsHintText);

    /// <summary>Dodatak poruci: gde je log sa detaljima; prazno kad folder nije poznat.</summary>
    public static string LogHint(string? logsDirectory) => LogHint(logsDirectory, LogHintText);

    private static string LogHint(string? logsDirectory, string text) =>
        string.IsNullOrWhiteSpace(logsDirectory) ? string.Empty : ParagraphBreak + text + Environment.NewLine + logsDirectory;

    /// <summary>
    /// Razlog za korisnika: poruka osnovnog izuzetka (omotači kao <see cref="AggregateException"/> ne govore ništa),
    /// u jednom redu i sa tačkom na kraju.
    /// </summary>
    public static string GetReason(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var message = string.Join(' ', exception.GetBaseException().Message
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        if (message.Length == 0)
        {
            return exception.GetBaseException().GetType().Name + ".";
        }

        return message.EndsWith('.') || message.EndsWith('!') || message.EndsWith('?') ? message : message + ".";
    }
}
