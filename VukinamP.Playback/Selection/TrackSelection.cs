using VukinamP.Core.Tracks;

namespace VukinamP.Playback.Selection;

/// <summary>
/// Rezultat <see cref="NextTrackSelector"/>-a: pesma, odakle je došla i novo stanje izbora.
/// Pozivalac upisuje <see cref="State"/> kad pesma krene, a <see cref="StateAfterFailure"/> kad ne može da se pusti.
/// Ako se izbor odbaci (npr. pesma učitana unapred, pa korisnik promeni queue), staro stanje ostaje netaknuto.
/// </summary>
/// <remarks>
/// Razlika između dva stanja je samo u istoriji: neuspela pesma se ne upisuje u istoriju, pa Prev ne vodi na nju.
/// U oba stanja je pesma potrošena iz queue-a, odnosno označena kao odsvirana u ciklusima, pa se neuspela pesma
/// pokušava ponovo tek u sledećem ciklusu. Kod kretanja kroz istoriju oba stanja su ista: pozicija prelazi preko
/// neuspele pesme, pa sledeći korak u istom smeru ide dalje.
/// </remarks>
public sealed record TrackSelection
{
    private TrackSelection(
        Track? track,
        TrackSelectionSource source,
        TrackSelectionState state,
        TrackSelectionState stateAfterFailure,
        PlannedTrack? plan = null)
    {
        Track = track;
        Source = source;
        State = state;
        StateAfterFailure = stateAfterFailure;
        Plan = plan;
    }

    /// <summary>
    /// Za automatski izbor: isti izbor kao plan (<see cref="TrackSelectionState.Planned"/>), da ostane sledeći ako
    /// korisnik pre njega doda pesme u queue. Null za ostale izvore.
    /// </summary>
    public PlannedTrack? Plan { get; }

    /// <summary>Izabrana pesma; null kad izbora nema (<see cref="TrackSelectionSource.None"/>).</summary>
    public Track? Track { get; }

    public TrackSelectionSource Source { get; }

    /// <summary>Stanje koje se upisuje kad pesma uspešno krene.</summary>
    public TrackSelectionState State { get; }

    /// <summary>Stanje koje se upisuje kad pesma ne može da se pusti.</summary>
    public TrackSelectionState StateAfterFailure { get; }

    public bool HasTrack => Track is not null;

    /// <summary>
    /// Nova pesma (queue, automatski ili ručni izbor). <paramref name="consumed"/> je stanje posle izbora,
    /// bez istorije; pesma se u istoriju upisuje samo u <see cref="State"/>.
    /// </summary>
    public static TrackSelection NewTrack(
        Track track,
        TrackSelectionSource source,
        TrackSelectionState consumed,
        PlannedTrack? plan = null)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(consumed);

        if (source is not (TrackSelectionSource.Queue or TrackSelectionSource.Auto or TrackSelectionSource.Manual))
        {
            throw new ArgumentException($"Nova pesma ne može imati izvor {source}.", nameof(source));
        }

        var played = consumed with { History = consumed.History.Record(track) };
        return new TrackSelection(track, source, played, consumed, plan);
    }

    /// <summary>Pesma iz istorije (Prev ili Next posle Prev); <paramref name="moved"/> ima pomerenu poziciju.</summary>
    public static TrackSelection FromHistory(TrackSelectionSource source, TrackSelectionState moved)
    {
        ArgumentNullException.ThrowIfNull(moved);

        if (source is not (TrackSelectionSource.HistoryForward or TrackSelectionSource.HistoryBack))
        {
            throw new ArgumentException($"Pesma iz istorije ne može imati izvor {source}.", nameof(source));
        }

        var track = moved.History.Current
            ?? throw new ArgumentException("Istorija nema trenutnu pesmu.", nameof(moved));

        return new TrackSelection(track, source, moved, moved);
    }

    /// <summary>Nema pesme; <paramref name="state"/> je stanje posle pokušaja izbora (npr. obrisani krediti).</summary>
    public static TrackSelection Nothing(TrackSelectionState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return new TrackSelection(null, TrackSelectionSource.None, state, state);
    }
}
