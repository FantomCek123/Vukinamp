namespace VukinamP.Infrastructure.Session.Json;

internal sealed record TransitionDocument
{
    public TimeSpan Elapsed { get; init; }

    public bool IsPaused { get; init; }

    /// <summary>Tranzicija uključena (nedostaje u starijem fajlu: uključena).</summary>
    public bool? IsEnabled { get; init; }
}
