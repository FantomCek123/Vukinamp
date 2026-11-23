using VukinamP.Core.Tracks;

namespace VukinamP.Playback.Ordering;

/// <summary>
/// Odluka politike redosleda: koja pesma ide i da li za nju plejlista počinje nov ciklus.
/// Politika ne menja stanje; stanje menja pozivalac (<see cref="PlaybackCycles.RestartCycle"/>, <see cref="PlaybackCycles.MarkPlayed"/>).
/// </summary>
public sealed record TrackOrderPick
{
    private TrackOrderPick(Track? track, bool startsNewCycle)
    {
        Track = track;
        StartsNewCycle = startsNewCycle;
    }

    /// <summary>Plejlista nema pesmu za puštanje.</summary>
    public static TrackOrderPick None { get; } = new(null, false);

    /// <summary>Izabrana pesma; null kad izbora nema.</summary>
    public Track? Track { get; }

    /// <summary>True ako je plejlista bila iscrpljena, pa pre puštanja kreće nov ciklus.</summary>
    public bool StartsNewCycle { get; }

    public bool HasTrack => Track is not null;

    public static TrackOrderPick Of(Track track, bool startsNewCycle)
    {
        ArgumentNullException.ThrowIfNull(track);

        return new TrackOrderPick(track, startsNewCycle);
    }
}
