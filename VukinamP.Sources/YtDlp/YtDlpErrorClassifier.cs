using VukinamP.Sources.Processes;

namespace VukinamP.Sources.YtDlp;

/// <summary>
/// Prepoznaje vrstu greške iz izlaza yt-dlp-a. Gledaju se redovi "ERROR:" (upozorenja često pominju iste reči, a
/// preuzimanje ipak uspe); ako ih nema, ceo izlaz greške. Redosled provere je bitan: "Video unavailable ... try again
/// later" je ograničenje broja zahteva (prolazno), a ne uklonjen video, a HTTP 403 je zastareo yt-dlp i kad uz njega piše
/// da stranica nije preuzeta. Poruke su na engleskom (yt-dlp nema prevode), pa je poređenje bez razlike velikih slova.
/// </summary>
public static class YtDlpErrorClassifier
{
    private const string ErrorPrefix = "ERROR:";

    // YouTube piše i pravi apostrof (you’re), pa se traže delovi bez njega.
    private static readonly string[] BotCheckPhrases =
    [
        "not a bot",
        "confirm you're not",
        "confirm you’re not",
    ];

    private static readonly string[] RateLimitPhrases =
    [
        "try again later",
        "http error 429",
        "too many requests",
        "rate-limited",
        "rate limited",
    ];

    private static readonly string[] UnavailablePhrases =
    [
        "video unavailable",
        "video is unavailable",
        "video is not available",
        "video has been removed",
        "has been removed by the uploader",
        "private video",
        "video is private",
        "playlist is private",
        "playlist does not exist",
        "this channel does not exist",
        "available in your country",
        "blocked it in your country",
        "account associated with this video has been terminated",
        "copyright",
        "members-only",
        "join this channel to get access",
        "confirm your age",
        "age-restricted",
        "inappropriate for some users",
        "unsupported url",
        "is not a valid url",
        "incomplete youtube id",
        "http error 404",
        "http error 410",
    ];

    private static readonly string[] OutdatedPhrases =
    [
        "http error 403",
        "403: forbidden",
        "unable to extract",
        "please report this issue",
        "confirm you are on the latest version",
        "nsig extraction failed",
        "signature extraction failed",
        "some formats may be missing",
        "requested format is not available",
        "no video formats found",
    ];

    private static readonly string[] TransientPhrases =
    [
        "unable to download webpage",
        "unable to download api page",
        "unable to download json metadata",
        "urlopen error",
        "getaddrinfo failed",
        "name resolution",
        "name or service not known",
        "timed out",
        "connection reset",
        "connection refused",
        "connection aborted",
        "remote end closed connection",
        "network is unreachable",
        "no route to host",
        "incompleteread",
        "ssl:",
        "[winerror 100",
        "http error 5",
        "giving up after",
    ];

    /// <summary>Greška neuspelog pokretanja (izlazni kod različit od 0 ili isteklo vreme).</summary>
    public static YtDlpError Classify(ProcessRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.TimedOut)
        {
            return new YtDlpError(YtDlpErrorKind.Transient, "isteklo vreme");
        }

        return Classify(result.StandardError);
    }

    /// <summary>Greška iz izlaza greške (stderr) yt-dlp-a.</summary>
    public static YtDlpError Classify(string standardError)
    {
        ArgumentNullException.ThrowIfNull(standardError);

        var errorLines = standardError
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.StartsWith(ErrorPrefix, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var text = errorLines.Count > 0 ? string.Join('\n', errorLines) : standardError;
        var message = GetMessage(errorLines, standardError);

        var kind = ContainsAny(text, BotCheckPhrases) ? YtDlpErrorKind.BotCheck
            : ContainsAny(text, RateLimitPhrases) ? YtDlpErrorKind.Transient
            : ContainsAny(text, UnavailablePhrases) ? YtDlpErrorKind.Unavailable
            : ContainsAny(text, OutdatedPhrases) ? YtDlpErrorKind.Outdated
            : ContainsAny(text, TransientPhrases) ? YtDlpErrorKind.Transient
            : YtDlpErrorKind.Unknown;

        return new YtDlpError(kind, message);
    }

    private static string GetMessage(List<string> errorLines, string standardError)
    {
        if (errorLines.Count > 0)
        {
            return errorLines[0][ErrorPrefix.Length..].Trim();
        }

        var lastLine = standardError
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault();
        return lastLine ?? "bez poruke";
    }

    private static bool ContainsAny(string text, string[] phrases)
        => phrases.Any(phrase => text.Contains(phrase, StringComparison.OrdinalIgnoreCase));
}
