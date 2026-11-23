using System.Collections.Immutable;

namespace VukinamP.Playback.Session;

/// <summary>Rezultat učitavanja sesije: stanje, odakle je pročitano i šta je usput preskočeno ili popravljeno.</summary>
public sealed record SessionLoadResult
{
    public SessionLoadResult(PlaybackSessionState state, SessionLoadSource source, IEnumerable<string> issues)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(issues);

        State = state;
        Source = source;
        Issues = [.. issues];
    }

    public PlaybackSessionState State { get; }

    public SessionLoadSource Source { get; }

    /// <summary>Opisi problema za log (oštećen fajl, preskočene stavke); prazno kad je sve u redu.</summary>
    public ImmutableArray<string> Issues { get; }
}
