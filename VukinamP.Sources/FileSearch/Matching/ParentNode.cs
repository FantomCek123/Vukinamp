namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>
/// Stavke koje su direktno u zadatom folderu (<c>parent:"C:\Muzika"</c>, kao u Everything-u); kosa crta na kraju i
/// velika i mala slova se ne računaju. Koristi se kad se u prozoru "Search" otvori folder.
/// </summary>
internal sealed class ParentNode : SearchNode
{
    private const char Separator = '\\';

    private readonly string _folder;

    public ParentNode(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        _folder = folder.TrimEnd(Separator, '/');
    }

    public override bool IsMatch(MatchCandidate candidate)
    {
        var path = candidate.Path;
        var separator = path.LastIndexOf(Separator);
        return separator > 0 && path[..separator].Equals(_folder, StringComparison.OrdinalIgnoreCase);
    }
}
