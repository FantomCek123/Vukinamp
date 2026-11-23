namespace VukinamP.Playback.Player;

/// <summary>Stanje tranzicije u trenutku snimka: sat, trajanje i težina svake plejliste.</summary>
/// <param name="Elapsed">Odbrojano vreme reprodukcije (može biti i posle trajanja).</param>
/// <param name="Duration">Trajanje tranzicije iz podešavanja.</param>
/// <param name="IsPaused">Tranzicija je ručno pauzirana.</param>
/// <param name="IsRunning">Sat trenutno broji (muzika svira i tranzicija nije pauzirana).</param>
/// <param name="Weights">Težina svake plejliste po redosledu skupa; zbir je 1 (prazan skup: bez težina).</param>
public sealed record TransitionSnapshot(
    TimeSpan Elapsed,
    TimeSpan Duration,
    bool IsPaused,
    bool IsRunning,
    IReadOnlyList<double> Weights)
{
    /// <summary>Tranzicija je uključena (kockica u prozoru plejliste).</summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>
    /// Tranzicija bira plejliste: uključena je i nije stigla do kraja. Inače sledeća pesma dolazi iz otvorene plejliste.
    /// </summary>
    public bool IsActive => IsEnabled && Elapsed < Duration;
}
