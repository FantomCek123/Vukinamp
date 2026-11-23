using System.Collections.Immutable;

namespace VukinamP.Playback.Session;

/// <summary>Rezultat učitavanja cele sesije: plejliste i stanje, odakle je stanje pročitano i šta je usput preskočeno.</summary>
public sealed record SessionSnapshotLoadResult
{
    public SessionSnapshotLoadResult(SessionSnapshot snapshot, SessionLoadSource source, IEnumerable<string> issues)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(issues);

        Snapshot = snapshot;
        Source = source;
        Issues = [.. issues];
    }

    public SessionSnapshot Snapshot { get; }

    /// <summary>Odakle je pročitan fajl stanja sesije.</summary>
    public SessionLoadSource Source { get; }

    /// <summary>Opisi problema za log (oštećen fajl, nedostupna plejlista, preskočeni redovi); prazno kad je sve u redu.</summary>
    public ImmutableArray<string> Issues { get; }
}
