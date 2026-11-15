namespace VuknamP.Playback.Session;

/// <summary>
/// Raspored prozora koji se pamti između pokretanja. Pripada UI-ju: kontroler ga ne zna, a pri čuvanju ga dodaje
/// composition root (<see cref="SessionSnapshot.WithWindows"/>). Položaj koji nije zapamćen (null) znači podrazumevano
/// mesto (prvo pokretanje, stariji fajl sesije).
/// </summary>
public sealed record WindowLayout
{
    /// <summary>Prvo pokretanje: prozor plejliste je zatvoren, glavni prozor je dvostruke veličine i na sredini ekrana.</summary>
    public static WindowLayout Default { get; } = new();

    /// <summary>Da li je prozor plejliste otvoren (dugme PL).</summary>
    public bool PlaylistVisible { get; init; }

    /// <summary>"Double size" (Ctrl+D) u glavnom prozoru; podrazumevano uključeno.</summary>
    public bool DoubleSize { get; init; } = true;

    /// <summary>Položaj glavnog prozora.</summary>
    public WindowPoint? MainLocation { get; init; }

    /// <summary>Položaj prozora plejliste (i kad je zatvoren, za sledeće otvaranje).</summary>
    public WindowPoint? PlaylistLocation { get; init; }

    /// <summary>Veličina prozora plejliste u pikselima skina.</summary>
    public WindowSize? PlaylistSize { get; init; }

    /// <summary>Položaj prozora Preferences.</summary>
    public WindowPoint? PreferencesLocation { get; init; }

    /// <summary>Položaj prozora Transition properties.</summary>
    public WindowPoint? TransitionLocation { get; init; }

    /// <summary>Položaj prozora pretrage fajlova ("Search", korak 31).</summary>
    public WindowPoint? SearchLocation { get; init; }

    /// <summary>Veličina prozora pretrage fajlova u pikselima ekrana.</summary>
    public WindowSize? SearchSize { get; init; }

    /// <summary>Da li je prozor "Video" otvoren (korak 34); ceo ekran se ne pamti.</summary>
    public bool VideoVisible { get; init; }

    /// <summary>Korisnik je isključio prozor "Video": ne otvara se sam dok ga ne uključi (Alt+V, meni).</summary>
    public bool VideoClosed { get; init; }

    /// <summary>Položaj prozora "Video" (u prozoru, ne na celom ekranu).</summary>
    public WindowPoint? VideoLocation { get; init; }

    /// <summary>Veličina prozora "Video" u pikselima ekrana.</summary>
    public WindowSize? VideoSize { get; init; }

    /// <summary>Da li je prozor "Visualization" (plamen od talasa zvuka) otvoren; ceo ekran se ne pamti.</summary>
    public bool VisualizationVisible { get; init; }

    /// <summary>Položaj prozora "Visualization" (u prozoru, ne na celom ekranu).</summary>
    public WindowPoint? VisualizationLocation { get; init; }

    /// <summary>Veličina prozora "Visualization" u pikselima ekrana.</summary>
    public WindowSize? VisualizationSize { get; init; }
}
