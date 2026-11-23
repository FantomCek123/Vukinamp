namespace VukinamP.Infrastructure.Session.Json;

internal sealed record CreditDocument
{
    public string? PlaylistId { get; init; }

    public double Credit { get; init; }
}
