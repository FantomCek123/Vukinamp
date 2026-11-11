namespace VuknamP.Infrastructure.Session.Json;

internal sealed record PlaylistDocument
{
    public string? Id { get; init; }

    public string? Path { get; init; }
}
