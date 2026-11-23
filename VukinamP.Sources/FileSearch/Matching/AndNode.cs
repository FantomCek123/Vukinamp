namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>Svi delovi moraju da se poklope (termini odvojeni razmakom).</summary>
internal sealed class AndNode(IReadOnlyList<SearchNode> children) : SearchNode
{
    public override bool IsMatch(MatchCandidate candidate)
    {
        foreach (var child in children)
        {
            if (!child.IsMatch(candidate))
            {
                return false;
            }
        }

        return true;
    }
}
