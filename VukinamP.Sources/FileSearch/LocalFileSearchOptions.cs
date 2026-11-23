using VukinamP.Sources.FileSearch.Index;

namespace VukinamP.Sources.FileSearch;

/// <summary>Podešavanja sopstvenog indeksa (koristi se kad Everything ne radi).</summary>
public sealed record LocalFileSearchOptions
{
    /// <summary>Koreni koji se indeksiraju; podrazumevano lokalni i prenosivi diskovi.</summary>
    public Func<IReadOnlyList<string>> GetRoots { get; init; } = FileIndexScanner.GetDefaultRoots;

    /// <summary>Fajl sačuvanog indeksa; null znači bez čuvanja (indeks se pravi pri svakom otvaranju).</summary>
    public string? IndexFile { get; init; }

    /// <summary>
    /// Koliko posle zatvaranja prozora "Search" indeks ostaje u memoriji (ponovno otvaranje je tada trenutno); posle
    /// toga se sačuva i oslobodi, da plejer ne drži desetine MB koje ne koristi.
    /// </summary>
    public TimeSpan UnloadDelay { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>Indeks stariji od ovoga se pri otvaranju prozora čita ponovo (u pozadini; stari rezultati važe dok traje).</summary>
    public TimeSpan RescanAge { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Koliko često se rezultati osvežavaju dok se diskovi prvi put čitaju (kad nema sačuvanog indeksa).</summary>
    public TimeSpan PublishInterval { get; init; } = TimeSpan.FromSeconds(1);
}
