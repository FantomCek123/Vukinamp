namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>Samo folderi (<c>folder:</c>, filter Folder) ili samo fajlovi (<c>file:</c>).</summary>
internal sealed class KindNode(bool folders) : SearchNode
{
    public override bool IsMatch(MatchCandidate candidate) => candidate.IsFolder == folders;
}
