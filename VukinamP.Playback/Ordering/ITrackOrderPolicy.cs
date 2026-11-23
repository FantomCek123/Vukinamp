using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Ordering;

/// <summary>
/// Politika redosleda: koja pesma ide iz već izabrane plejliste. Nema stanje (osim izvora slučajnosti):
/// ciklusi i nedavne pesme dolaze iz stanja sesije, a odluka se vraća kao <see cref="TrackOrderPick"/>.
/// </summary>
public interface ITrackOrderPolicy
{
    /// <summary>
    /// Da li plejlista sada može da da pesmu. Od ovoga zavisi da li je plejlista dostupna u izboru plejliste;
    /// nedostupna se preskače, a njena težina se raspoređuje na ostale.
    /// </summary>
    bool CanPick(Playlist playlist, PlaylistCycle cycle);

    /// <summary>
    /// Bira sledeću pesmu iz <paramref name="playlist"/>. Vraća <see cref="TrackOrderPick.None"/>
    /// ako <see cref="CanPick"/> vraća false.
    /// </summary>
    TrackOrderPick Pick(Playlist playlist, PlaylistCycle cycle, RecentTracks recent, TrackOrderOptions options);
}
