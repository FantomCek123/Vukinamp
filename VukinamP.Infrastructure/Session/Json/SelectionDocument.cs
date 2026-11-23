namespace VukinamP.Infrastructure.Session.Json;

internal sealed record SelectionDocument
{
    public IReadOnlyList<TrackDocument>? Queue { get; init; }

    public HistoryDocument? History { get; init; }

    public IReadOnlyList<CycleDocument>? Cycles { get; init; }

    /// <summary>TrackId-jevi od najstarije do najnovije.</summary>
    public IReadOnlyList<string>? Recent { get; init; }

    public IReadOnlyList<CreditDocument>? Credits { get; init; }
}
