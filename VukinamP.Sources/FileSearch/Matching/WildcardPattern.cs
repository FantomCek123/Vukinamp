namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>Džokeri kao u Everything-u: <c>*</c> je bilo koliko znakova (i nijedan), <c>?</c> tačno jedan; poklapa se ceo tekst.</summary>
internal static class WildcardPattern
{
    public const char AnyCharacters = '*';
    public const char AnyCharacter = '?';

    public static bool HasWildcards(ReadOnlySpan<char> text) => text.IndexOfAny(AnyCharacters, AnyCharacter) >= 0;

    /// <summary>Da li ceo <paramref name="text"/> odgovara šablonu (pohlepno, sa vraćanjem na poslednju zvezdicu).</summary>
    public static bool IsMatch(ReadOnlySpan<char> text, ReadOnlySpan<char> pattern)
    {
        var t = 0;
        var p = 0;
        var star = -1;
        var resume = 0;

        while (t < text.Length)
        {
            if (p < pattern.Length && (pattern[p] == AnyCharacter || pattern[p] == text[t]))
            {
                t++;
                p++;
            }
            else if (p < pattern.Length && pattern[p] == AnyCharacters)
            {
                star = p++;
                resume = t;
            }
            else if (star >= 0)
            {
                p = star + 1;
                t = ++resume;
            }
            else
            {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == AnyCharacters)
        {
            p++;
        }

        return p == pattern.Length;
    }
}
