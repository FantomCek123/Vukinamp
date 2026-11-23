using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Session;

namespace VukinamP.Playback.Player;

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

    /// <summary>
    /// Isti početak, ali poslednja pesma kreće od početka (podešavanje "Resume last track position on startup"
    /// isključeno). Ostalo stanje (pesma, queue, tranzicija) ostaje.
    /// </summary>
    public PlayerStartup WithoutResumePosition() =>
        Session.ResumePosition == TimeSpan.Zero ? this : this with { Session = Session with { ResumePosition = TimeSpan.Zero } };

    /// <summary>
    /// Pesme koje plejer zna pri pokretanju, svaka jednom: iz plejlisti (po redosledu tranzicije), pa iz queue-a koje
    /// nema ni u jednoj plejlisti. Pesma iz plejliste ima prednost, jer nosi metapodatke iz M3U, a sesija pamti samo
    /// lokaciju. Poslednja puštena pesma (ako je među njima) je prva, da se njen naslov prvi učita.
    /// </summary>
    public IReadOnlyList<Track> GetKnownTracks()
    {
        var seen = new HashSet<TrackId>();
        var tracks = new List<Track>();
        foreach (var track in Playlists.Playlists.SelectMany(playlist => playlist.Tracks).Concat(Session.Selection.Queue.Tracks))
        {
            if (seen.Add(track.Id))
            {
                tracks.Add(track);
            }
        }

        if (Session.Selection.History.Current is { } current)
        {
            var index = tracks.FindIndex(track => track.Id == current.Id);
            if (index > 0)
            {
                var latest = tracks[index];
                tracks.RemoveAt(index);
                tracks.Insert(0, latest);
            }
        }

        return tracks;
    }
}
