namespace VuknamP.Infrastructure.Session.Json;

internal sealed record WindowsDocument
{
    public bool PlaylistVisible { get; init; }

    /// <summary>Nedostaje u starijem fajlu: podrazumevano uključeno.</summary>
    public bool? DoubleSize { get; init; }

    public PointDocument? Main { get; init; }

    public PointDocument? Playlist { get; init; }

    public SizeDocument? PlaylistSize { get; init; }

    public PointDocument? Preferences { get; init; }

    public PointDocument? Transition { get; init; }
}
