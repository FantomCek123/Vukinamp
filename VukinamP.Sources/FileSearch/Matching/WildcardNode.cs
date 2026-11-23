namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>Termin sa džokerima (<c>*.mp3</c>): kao u Everything-u, šablon mora da obuhvati celo ime (ili celu putanju).</summary>
internal sealed class WildcardNode(string pattern, bool inPath) : SearchNode
{
    public override bool IsMatch(MatchCandidate candidate) =>
        WildcardPattern.IsMatch(inPath ? candidate.FoldedPath : candidate.FoldedName, pattern);
}
