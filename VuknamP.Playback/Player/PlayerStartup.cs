using VuknamP.Playback.Playlists;
using VuknamP.Playback.Session;

namespace VuknamP.Playback.Player;

/// <summary>Odakle plejer kreće: plejliste (učitane iz M3U fajlova) i zapamćeno stanje sesije.</summary>
/// <param name="Playlists">Plejliste po redosledu tranzicije.</param>
/// <param name="Session">Zapamćeno stanje; ciklusi se usklađuju sa plejlistama.</param>
public sealed record PlayerStartup(PlaylistSet Playlists, PlaybackSessionState Session)
{
    /// <summary>Prvo pokretanje: bez plejlisti i bez zapamćenog stanja.</summary>
    public static PlayerStartup Empty { get; } = new(PlaylistSet.Empty, PlaybackSessionState.Initial);
}
