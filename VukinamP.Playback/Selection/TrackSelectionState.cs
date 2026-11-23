using VukinamP.Playback.History;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;

namespace VukinamP.Playback.Selection;

/// <summary>
/// Sve stanje izbora pesama: queue, istorija, ciklusi plejlisti i krediti deficit metoda.
/// Deo je stanja sesije; pravila izbora ga samo čitaju i vraćaju novu verziju u rezultatu.
/// </summary>
public sealed record TrackSelectionState
{
    /// <summary>Početno stanje: prazan queue i istorija, novi ciklusi, bez kredita.</summary>
    public static TrackSelectionState Empty { get; } = new();

    public PlayQueue Queue
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = PlayQueue.Empty;

    public PlaybackHistory History
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = PlaybackHistory.Empty;

    public PlaybackCycles Cycles
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = PlaybackCycles.Empty;

    public PlaylistCredits Credits
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = PlaylistCredits.Empty;

    /// <summary>
    /// Automatski izbor određen pre nego što je korisnik dodao pesme u queue; pušta se kad se queue isprazni.
    /// Ne čuva se u sesiji.
    /// </summary>
    public PlannedTrack? Planned { get; init; }

    /// <summary>
    /// Usklađuje stanje posle izmene skupa plejlisti (vidi <see cref="PlaybackCycles.Reconcile"/>).
    /// Queue i istorija ne zavise od plejlisti, a krediti se usklađuju sami pri sledećem izboru. Planirana pesma koja
    /// više nije u svojoj plejlisti se zaboravlja.
    /// </summary>
    public TrackSelectionState Reconcile(PlaylistSet playlists)
    {
        ArgumentNullException.ThrowIfNull(playlists);

        var cycles = Cycles.Reconcile(playlists);
        var planned = Planned is { } plan && playlists.TryGet(plan.PlaylistId, out var source) && source.Contains(plan.TrackId)
            ? Planned
            : null;

        return ReferenceEquals(cycles, Cycles) && planned == Planned ? this : this with { Cycles = cycles, Planned = planned };
    }
}
