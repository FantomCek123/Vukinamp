using VukinamP.Core.Playlists;
using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Transitions;

/// <summary>
/// Težine plejlisti za izbor sledeće pesme (čista funkcija). Dok tranzicija traje, to su težine krive. Kad stigne do
/// kraja, tranzicija se gasi (odluka korisnika posle koraka 34): sledeća pesma dolazi iz plejliste koja je otvorena u
/// prozoru plejliste, a ne zauvek iz poslednje.
/// </summary>
public static class TransitionWeights
{
    /// <param name="openPlaylistId">Plejlista otvorena u prozoru plejliste; null kad nije poznata.</param>
    /// <param name="isEnabled">Tranzicija je uključena (kockica u prozoru plejliste); isključena se ponaša kao gotova.</param>
    /// <returns>
    /// Posle kraja tranzicije (ili kad je isključena): 1 za otvorenu plejlistu i 0 za ostale, ako otvorena postoji i ima
    /// pesama; inače težine krive.
    /// </returns>
    public static IReadOnlyList<double> Get(TransitionSchedule schedule, TimeSpan elapsed, PlaylistSet playlists, PlaylistId? openPlaylistId, bool isEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(playlists);

        if (IsOpenPlaylistInCharge(schedule, elapsed, playlists, openPlaylistId, isEnabled))
        {
            var weights = new double[playlists.Count];
            weights[playlists.IndexOf(openPlaylistId!.Value)] = 1;
            return weights;
        }

        return schedule.GetWeights(elapsed, playlists.Count);
    }

    /// <summary>
    /// Da li je tranzicija gotova ili isključena, pa sledeću pesmu bira otvorena plejlista (postoji i nije prazna).
    /// </summary>
    public static bool IsOpenPlaylistInCharge(TransitionSchedule schedule, TimeSpan elapsed, PlaylistSet playlists, PlaylistId? openPlaylistId, bool isEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(playlists);

        return (!isEnabled || schedule.IsComplete(elapsed))
            && openPlaylistId is { } id
            && playlists.TryGet(id, out var playlist)
            && !playlist.IsEmpty;
    }
}
