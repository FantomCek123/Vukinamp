namespace VukinamP.Sources.FileSearch;

/// <summary>Prekidači pretrage iz menija "Search" (kao u Everything-u); svi su podrazumevano isključeni.</summary>
/// <param name="MatchCase">Razlikuje velika i mala slova (Ctrl+I).</param>
/// <param name="MatchWholeWord">Reč se traži cela, ne kao deo druge reči (Ctrl+B).</param>
/// <param name="MatchPath">Traži se u celoj putanji, ne samo u imenu (Ctrl+U).</param>
/// <param name="MatchDiacritics">Razlikuje slova sa kvačicama ("c" ne nalazi "ć"; Ctrl+M).</param>
/// <param name="Regex">Ceo tekst pretrage je regularni izraz (Ctrl+R).</param>
public readonly record struct FileSearchOptions(
    bool MatchCase,
    bool MatchWholeWord,
    bool MatchPath,
    bool MatchDiacritics,
    bool Regex);
