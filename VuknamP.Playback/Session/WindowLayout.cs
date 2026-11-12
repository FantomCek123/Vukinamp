namespace VuknamP.Playback.Session;

/// <summary>
/// Raspored prozora koji se pamti između pokretanja. Pripada UI-ju: kontroler ga ne zna, a pri čuvanju ga dodaje
/// composition root (<see cref="SessionSnapshot.WithWindows"/>). Položaj i veličina prozora dolaze u koraku 29.
/// </summary>
public sealed record WindowLayout
{
    /// <summary>Prvo pokretanje: prozor plejliste je zatvoren.</summary>
    public static WindowLayout Default { get; } = new();

    /// <summary>Da li je prozor plejliste otvoren (dugme PL).</summary>
    public bool PlaylistVisible { get; init; }
}
