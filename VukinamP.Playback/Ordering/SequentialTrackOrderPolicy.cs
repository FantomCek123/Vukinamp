using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Ordering;

/// <summary>
/// Shuffle isključen: pesme idu redom, po redosledu u plejlisti, bez ponavljanja u ciklusu.
/// Iscrpljena plejlista nije dostupna; nov ciklus (repeat) pokreće pozivalac kad su sve plejliste iscrpljene.
/// </summary>
/// <remarks>
/// Sledeća je prva neodsvirana pesma posle poslednje izabrane iz ove plejliste (sidro), pa neodsvirane pre nje.
/// Zato promena redosleda usred ciklusa ne vraća plejer na početak, a prelaz sa shuffle-a nastavlja od poslednje pesme.
/// </remarks>
public sealed class SequentialTrackOrderPolicy : ITrackOrderPolicy
{
    private const int NoAnchor = -1;

    public static SequentialTrackOrderPolicy Instance { get; } = new();

    public bool CanPick(Playlist playlist, PlaylistCycle cycle)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        ArgumentNullException.ThrowIfNull(cycle);

        return cycle.HasUnplayed(playlist);
    }

    public TrackOrderPick Pick(Playlist playlist, PlaylistCycle cycle, RecentTracks recent, TrackOrderOptions options)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        ArgumentNullException.ThrowIfNull(cycle);
        ArgumentNullException.ThrowIfNull(recent);
        ArgumentNullException.ThrowIfNull(options);

        var tracks = playlist.Tracks;
        var anchor = cycle.LastPicked is { } lastPicked ? playlist.IndexOf(lastPicked) : NoAnchor;

        // Prvo posle sidra do kraja, pa od početka do sidra (uključujući i njega, ako nije odsvirano).
        for (var i = anchor + 1; i < tracks.Length; i++)
        {
            if (!cycle.IsPlayed(tracks[i].Id))
            {
                return TrackOrderPick.Of(tracks[i], startsNewCycle: false);
            }
        }

        for (var i = 0; i <= anchor; i++)
        {
            if (!cycle.IsPlayed(tracks[i].Id))
            {
                return TrackOrderPick.Of(tracks[i], startsNewCycle: false);
            }
        }

        return TrackOrderPick.None;
    }
}
