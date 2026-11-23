namespace VukinamP.Infrastructure.Session.Json;

internal sealed record CycleDocument
{
    public string? PlaylistId { get; init; }

    public IReadOnlyList<string>? Played { get; init; }

    public string? LastPicked { get; init; }
}
