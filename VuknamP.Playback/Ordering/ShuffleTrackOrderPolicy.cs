using VuknamP.Core.Tracks;
using VuknamP.Playback.Playlists;

namespace VuknamP.Playback.Ordering;

/// <summary>
/// Shuffle uključen: pesma se bira nasumično među neodsviranim pesmama plejliste.
/// Iscrpljena plejlista odmah kreće nov ciklus (samo ona), pa je svaka neprazna plejlista uvek dostupna
/// i težine iz tranzicije ostaju tačne i kad je jedna plejlista kraća. Plejer zato nikad ne staje sam.
/// </summary>
/// <remarks>
/// Anti-repeat: pesme iz poslednjih N odsviranih (<see cref="TrackOrderOptions.AntiRepeatCount"/>, iz svih plejlisti)
/// ne biraju se dok ima drugih kandidata. Ako su svi kandidati među njima (plejlista kraća od N),
/// bira se kandidat koji je odsviran najdavnije, pa se ista pesma ne čuje dvaput zaredom.
/// Pravilo važi za svaki izbor, ali u praksi deluje na početku novog ciklusa: usred ciklusa
/// neodsvirane pesme po pravilu nisu među nedavnim.
/// </remarks>
public sealed class ShuffleTrackOrderPolicy : ITrackOrderPolicy
{
    private readonly Random _random;

    /// <summary>Politika sa deljenim izvorom slučajnosti (<see cref="Random.Shared"/>).</summary>
    public ShuffleTrackOrderPolicy()
        : this(Random.Shared)
    {
    }

    /// <summary>Politika sa zadatim izvorom slučajnosti (npr. sa seed-om, za testove).</summary>
    public ShuffleTrackOrderPolicy(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        _random = random;
    }

    public bool CanPick(Playlist playlist, PlaylistCycle cycle)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        ArgumentNullException.ThrowIfNull(cycle);

        return !playlist.IsEmpty;
    }

    public TrackOrderPick Pick(Playlist playlist, PlaylistCycle cycle, RecentTracks recent, TrackOrderOptions options)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        ArgumentNullException.ThrowIfNull(cycle);
        ArgumentNullException.ThrowIfNull(recent);
        ArgumentNullException.ThrowIfNull(options);

        if (playlist.IsEmpty)
        {
            return TrackOrderPick.None;
        }

        var pool = Unplayed(playlist, cycle);
        var startsNewCycle = pool.Count == 0;
        if (startsNewCycle)
        {
            pool = [.. playlist.Tracks];
        }

        var blocked = recent.Last(options.AntiRepeatCount);
        var eligible = pool.FindAll(track => !blocked.Contains(track.Id));

        var track = eligible.Count > 0
            ? eligible[_random.Next(eligible.Count)]
            : LeastRecentlyPlayed(pool, recent);

        return TrackOrderPick.Of(track, startsNewCycle);
    }

    private static List<Track> Unplayed(Playlist playlist, PlaylistCycle cycle)
    {
        var unplayed = new List<Track>(playlist.Count);
        foreach (var track in playlist.Tracks)
        {
            if (!cycle.IsPlayed(track.Id))
            {
                unplayed.Add(track);
            }
        }

        return unplayed;
    }

    // Svi kandidati su nedavni: uzima se onaj sa najvećim rangom (najdavnije odsviran); kod jednakih, raniji u plejlisti.
    private static Track LeastRecentlyPlayed(List<Track> pool, RecentTracks recent)
    {
        var best = pool[0];
        var bestRank = recent.RecencyRank(best.Id);

        for (var i = 1; i < pool.Count; i++)
        {
            var rank = recent.RecencyRank(pool[i].Id);
            if (rank > bestRank)
            {
                best = pool[i];
                bestRank = rank;
            }
        }

        return best;
    }
}
