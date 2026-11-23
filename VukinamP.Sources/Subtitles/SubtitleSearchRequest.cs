namespace VukinamP.Sources.Subtitles;

/// <summary>
/// Šta se traži na internetu: titlovi za film ili epizodu (naziv, sezona, epizoda, otisak fajla) ili tekst pesme
/// (izvođač, naslov, trajanje).
/// </summary>
public sealed record SubtitleSearchRequest
{
    /// <summary>Naziv filma ili serije (za pesmu: "Izvođač - Naslov").</summary>
    public string Query
    {
        get;
        init => field = value ?? string.Empty;
    } = string.Empty;

    public int? Season { get; init; }

    public int? Episode { get; init; }

    /// <summary>Video fajl: iz njega se računa otisak (<see cref="MovieHash"/>) za tačno poklapanje izdanja.</summary>
    public string? FilePath { get; init; }

    /// <summary>Otisak fajla (OpenSubtitles hash, 16 heksadecimalnih cifara); računa se iz <see cref="FilePath"/>.</summary>
    public string? MovieHash { get; init; }

    public long? FileSize { get; init; }

    /// <summary>Jezici po redu želje (prvi je najvažniji).</summary>
    public IReadOnlyList<SubtitleLanguage> Languages { get; init; } = [];

    /// <summary>Izvođač pesme (tekst pesme).</summary>
    public string Artist
    {
        get;
        init => field = value ?? string.Empty;
    } = string.Empty;

    /// <summary>Naslov pesme (tekst pesme).</summary>
    public string Title
    {
        get;
        init => field = value ?? string.Empty;
    } = string.Empty;

    /// <summary>Trajanje pesme: tekst iste dužine je verovatno za isto izdanje.</summary>
    public TimeSpan? Duration { get; init; }
}
