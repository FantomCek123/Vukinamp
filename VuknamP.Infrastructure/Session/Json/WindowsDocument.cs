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

    /// <summary>Prozor pretrage fajlova (od koraka 31; nedostaje u starijem fajlu).</summary>
    public PointDocument? Search { get; init; }

    public SizeDocument? SearchSize { get; init; }

    /// <summary>Prozor "Video" (od koraka 34; nedostaje u starijem fajlu: zatvoren).</summary>
    public bool? VideoVisible { get; init; }

    /// <summary>Korisnik je isključio prozor "Video" (nedostaje u starijem fajlu: nije).</summary>
    public bool? VideoClosed { get; init; }

    public PointDocument? Video { get; init; }

    public SizeDocument? VideoSize { get; init; }

    /// <summary>Prozor "Visualization" (nedostaje u starijem fajlu: zatvoren).</summary>
    public bool? VisualizationVisible { get; init; }

    public PointDocument? Visualization { get; init; }

    public SizeDocument? VisualizationSize { get; init; }
}
