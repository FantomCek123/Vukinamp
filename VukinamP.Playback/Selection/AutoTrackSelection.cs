using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;

namespace VukinamP.Playback.Selection;

/// <summary>
/// Rezultat automatskog izbora: izabrana pesma i novo stanje (ciklusi, krediti) koje pozivalac upisuje u sesiju.
/// Ako se izbor odbaci, staro stanje ostaje netaknuto.
/// </summary>
public sealed record AutoTrackSelection
{
    private AutoTrackSelection(
        Track? track,
        PlaylistId? playlistId,
        PlaylistPickKind pickKind,
        bool restartedAll,
        PlaybackCycles cycles,
        PlaylistCredits credits)
    {
        Track = track;
        PlaylistId = playlistId;
        PickKind = pickKind;
        RestartedAll = restartedAll;
        Cycles = cycles;
        Credits = credits;
    }

    /// <summary>Izabrana pesma; null kad plejer treba da stane (sve odsvirano bez Repeat-a, ili nema pesama).</summary>
    public Track? Track { get; }

    /// <summary>Plejlista iz koje je pesma izabrana; null kad izbora nema.</summary>
    public PlaylistId? PlaylistId { get; }

    /// <summary>Kako je izabrana plejlista (deficit metod ili rezervni izbor).</summary>
    public PlaylistPickKind PickKind { get; }

    /// <summary>True ako su sve pesme bile odsvirane, pa je zbog Repeat-a sve krenulo ispočetka.</summary>
    public bool RestartedAll { get; }

    /// <summary>Ciklusi posle izbora; izabrana pesma je već označena kao odsvirana.</summary>
    public PlaybackCycles Cycles { get; }

    /// <summary>Krediti deficit metoda posle izbora.</summary>
    public PlaylistCredits Credits { get; }

    public bool HasTrack => Track is not null;

    public static AutoTrackSelection Selected(
        Track track,
        PlaylistId playlistId,
        PlaylistPickKind pickKind,
        bool restartedAll,
        PlaybackCycles cycles,
        PlaylistCredits credits)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(cycles);
        ArgumentNullException.ThrowIfNull(credits);

        if (pickKind == PlaylistPickKind.None)
        {
            throw new ArgumentException("Izbor sa pesmom ne može biti vrste None.", nameof(pickKind));
        }

        return new AutoTrackSelection(track, playlistId, pickKind, restartedAll, cycles, credits);
    }

    public static AutoTrackSelection Nothing(PlaybackCycles cycles, PlaylistCredits credits)
    {
        ArgumentNullException.ThrowIfNull(cycles);
        ArgumentNullException.ThrowIfNull(credits);

        return new AutoTrackSelection(null, null, PlaylistPickKind.None, restartedAll: false, cycles, credits);
    }
}
