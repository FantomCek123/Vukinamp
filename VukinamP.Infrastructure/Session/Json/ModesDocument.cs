namespace VukinamP.Infrastructure.Session.Json;

internal sealed record ModesDocument
{
    public bool Shuffle { get; init; }

    public bool Repeat { get; init; }
}
