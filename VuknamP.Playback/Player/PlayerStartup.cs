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

    /// <summary>
    /// Početak iz zapamćene sesije. Bez ijedne plejliste (prvo pokretanje, nedostupni fajlovi) pravi se jedna prazna sa
    /// imenom <paramref name="defaultPlaylistName"/>, jer UI dodaje pesme u izabranu plejlistu.
    /// </summary>
    public static PlayerStartup FromSession(SessionSnapshot session, string defaultPlaylistName)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultPlaylistName);

        var playlists = session.Playlists.IsEmpty
            ? new PlaylistSet([Playlist.Create(defaultPlaylistName)])
            : session.Playlists;

        return new PlayerStartup(playlists, session.State);
    }
}
