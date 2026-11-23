using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Session;

/// <summary>
/// Sve što se pamti između pokretanja, uzeto u istom trenutku: plejliste sa pesmama i stanje sesije.
/// Nepromenljivo je, pa se predaje niti periodičnog čuvanja bez zaključavanja.
/// </summary>
/// <remarks>
/// Jednakost: stanje se poredi po vrednosti, a plejliste po referenci. Skup plejlisti je nepromenljiv i izmena pravi
/// novu instancu, pa ista referenca znači iste pesme, a čuvanje preskače snimak koji se nije promenio.
/// </remarks>
public sealed record SessionSnapshot
{
    public SessionSnapshot(PlaylistSet playlists, PlaybackSessionState state)
    {
        ArgumentNullException.ThrowIfNull(playlists);
        ArgumentNullException.ThrowIfNull(state);

        Playlists = playlists;
        State = state;
    }

    /// <summary>Prvo pokretanje: bez plejlisti i bez zapamćenog stanja.</summary>
    public static SessionSnapshot Initial { get; } = new(PlaylistSet.Empty, PlaybackSessionState.Initial);

    /// <summary>Plejliste po redosledu tranzicije, sa pesmama.</summary>
    public PlaylistSet Playlists { get; }

    /// <summary>
    /// Stanje sesije. <see cref="PlaybackSessionState.Playlists"/> su M3U fajlovi poznatih plejlisti; store sam dodeljuje
    /// fajl plejlisti koja ga nema i izostavlja fajlove plejlisti kojih više nema.
    /// </summary>
    public PlaybackSessionState State { get; }

    /// <summary>Isti snimak sa rasporedom prozora koji zna samo UI (kontroler ga ne prati).</summary>
    public SessionSnapshot WithWindows(WindowLayout windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        return windows == State.Windows ? this : new SessionSnapshot(Playlists, State with { Windows = windows });
    }
}
