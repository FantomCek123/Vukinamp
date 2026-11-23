namespace VukinamP.Sources.FileSearch;

/// <summary>
/// Deo rezultata jedne pretrage: ukupan broj pogodaka i stavke od <see cref="Offset"/> (lista je virtuelna, pa traži
/// samo ono što se vidi).
/// </summary>
/// <param name="Query">Pretraga na koju je ovo odgovor.</param>
/// <param name="TotalCount">Ukupan broj pogodaka.</param>
/// <param name="Offset">Redni broj prve stavke u <paramref name="Items"/>.</param>
/// <param name="Items">Stavke od <paramref name="Offset"/>; može ih biti manje nego što je traženo (kraj liste).</param>
/// <param name="Error">Poruka korisniku kad pretraga ne može da se izvrši (npr. neispravan regularni izraz).</param>
public sealed record FileSearchPage(
    FileSearchQuery Query,
    int TotalCount,
    int Offset,
    IReadOnlyList<FileSearchItem> Items,
    string? Error = null)
{
    /// <summary>Prazan odgovor (indeks se još učitava, Everything još čita bazu).</summary>
    public static FileSearchPage Empty(FileSearchQuery query, int offset = 0) => new(query, 0, offset, []);
}
