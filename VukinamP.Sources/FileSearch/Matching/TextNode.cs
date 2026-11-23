namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>
/// Tekst koji se traži u imenu (ili u putanji): <paramref name="term"/> je već sveden kao i ime (mala slova, bez
/// kvačica), pa je poređenje obično poređenje znakova.
/// </summary>
internal sealed class TextNode(string term, bool wholeWord, bool inPath) : SearchNode
{
    public override bool IsMatch(MatchCandidate candidate)
    {
        var text = inPath ? candidate.FoldedPath : candidate.FoldedName;
        if (!wholeWord)
        {
            return text.Contains(term, StringComparison.Ordinal);
        }

        var start = 0;
        while (start <= text.Length - term.Length)
        {
            var found = text[start..].IndexOf(term, StringComparison.Ordinal);
            if (found < 0)
            {
                return false;
            }

            var begin = start + found;
            var end = begin + term.Length;
            if ((begin == 0 || !IsWordCharacter(text[begin - 1])) && (end == text.Length || !IsWordCharacter(text[end])))
            {
                return true;
            }

            start = begin + 1;
        }

        return false;
    }

    private static bool IsWordCharacter(char c) => char.IsLetterOrDigit(c);
}
