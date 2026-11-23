using System.Text.RegularExpressions;

namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>Regularni izraz nad imenom (ili putanjom), bez svođenja: izraz sam kaže šta razlikuje.</summary>
internal sealed class RegexNode(Regex regex, bool inPath) : SearchNode
{
    public override bool IsMatch(MatchCandidate candidate) => regex.IsMatch(inPath ? candidate.Path : candidate.Name);
}
