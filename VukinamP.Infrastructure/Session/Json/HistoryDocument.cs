namespace VukinamP.Infrastructure.Session.Json;

internal sealed record HistoryDocument
{
    public IReadOnlyList<TrackDocument>? Entries { get; init; }

    public int Position { get; init; }
}
