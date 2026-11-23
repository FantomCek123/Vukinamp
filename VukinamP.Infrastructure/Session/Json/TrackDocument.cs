namespace VukinamP.Infrastructure.Session.Json;

internal sealed record TrackDocument
{
    /// <summary>Vrsta lokacije (<see cref="ISessionLocationCodec.Kind"/>).</summary>
    public string? Kind { get; init; }

    public string? Location { get; init; }

    public string? Title { get; init; }

    public string? Artist { get; init; }

    public TimeSpan? Duration { get; init; }
}
