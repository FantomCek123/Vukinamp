using System.Collections.Frozen;

namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>
/// Fajl sa jednom od ekstenzija (<c>ext:mp3;flac</c>, filteri Audio, Video…). Folderi se ne poklapaju. Prazan skup
/// propušta fajlove bez ekstenzije.
/// </summary>
internal sealed class ExtensionNode : SearchNode
{
    private readonly FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> _lookup;
    private readonly bool _isEmpty;

    public ExtensionNode(FrozenSet<string> extensions)
    {
        ArgumentNullException.ThrowIfNull(extensions);

        _lookup = extensions.GetAlternateLookup<ReadOnlySpan<char>>();
        _isEmpty = extensions.Count == 0;
    }

    public override bool IsMatch(MatchCandidate candidate)
    {
        if (candidate.IsFolder)
        {
            return false;
        }

        var extension = candidate.Extension;
        return _isEmpty ? extension.IsEmpty : _lookup.Contains(extension);
    }
}
