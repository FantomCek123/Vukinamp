namespace VukinamP.Sources.YtDlp;

/// <summary>Vrsta greške yt-dlp-a, po kojoj se odlučuje šta dalje (odeljak 7).</summary>
public enum YtDlpErrorKind
{
    /// <summary>Nepoznata greška; ne ponavlja se.</summary>
    Unknown,

    /// <summary>Trajna: video uklonjen, privatan, blokiran u regionu, ograničen godinama, neispravan link. Pesma je nedostupna.</summary>
    Unavailable,

    /// <summary>Prolazna: mreža, server, previše zahteva, isteklo vreme. Ponavlja se 1–2 puta.</summary>
    Transient,

    /// <summary>yt-dlp verovatno zastareo (HTTP 403, extractor greška): odmah se ažurira i pokušava još jednom.</summary>
    Outdated,

    /// <summary>YouTube traži potvrdu "nisi bot"; ponavljanje ne pomaže, korisnik dobija poruku.</summary>
    BotCheck,

    /// <summary>yt-dlp ili Deno nisu mogli da se preuzmu ili pokrenu (npr. nema interneta pri prvom korišćenju).</summary>
    ToolUnavailable,
}
