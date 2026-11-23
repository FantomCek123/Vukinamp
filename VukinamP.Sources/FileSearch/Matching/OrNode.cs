namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>Bar jedan deo mora da se poklopi (termini odvojeni sa <c>|</c>).</summary>
internal sealed class OrNode(IReadOnlyList<SearchNode> children) : SearchNode
{
    public override bool IsMatch(MatchCandidate candidate)
    {
        foreach (var child in children)
        {
            if (child.IsMatch(candidate))
            {
                return true;
            }
        }

        return false;
    }
}
