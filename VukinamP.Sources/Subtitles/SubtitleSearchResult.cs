namespace VukinamP.Sources.Subtitles;

/// <summary>Jedan pronađen titl ili tekst pesme.</summary>
/// <param name="Provider">Servis koji ga je našao i koji ga skida.</param>
/// <param name="Id">Oznaka kod servisa (za uklanjanje duplikata).</param>
/// <param name="FileName">Ime fajla kod servisa (za pesmu: izvođač, naslov i album).</param>
/// <param name="Language">Jezik; null kad ga program ne zna (tekst pesme).</param>
/// <param name="LanguageName">Jezik za prikaz.</param>
/// <param name="Format">Ekstenzija bez tačke: <c>srt</c>, <c>vtt</c> ili <c>lrc</c>.</param>
public sealed record SubtitleSearchResult(
    ISubtitleProvider Provider,
    string Id,
    string FileName,
    SubtitleLanguage? Language,
    string LanguageName,
    string Format)
{
    /// <summary>Koliko puta je skinut (popularnost); 0 kad servis to ne javlja.</summary>
    public int Downloads { get; init; }

    /// <summary>Titl je za baš ovaj fajl (otisak fajla), ili tekst za pesmu iste dužine.</summary>
    public bool IsExactMatch { get; init; }

    /// <summary>Adresa za skidanje; null kad je sadržaj već stigao uz rezultat (<see cref="Content"/>).</summary>
    public Uri? DownloadUri { get; init; }

    /// <summary>Sadržaj koji je stigao uz rezultat (LRCLIB daje tekst odmah).</summary>
    public string? Content { get; init; }
}
