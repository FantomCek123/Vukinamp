namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>Deo ne sme da se poklopi (termin sa <c>!</c> ispred).</summary>
internal sealed class NotNode(SearchNode child) : SearchNode
{
    public override bool IsMatch(MatchCandidate candidate) => !child.IsMatch(candidate);
}
