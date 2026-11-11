using VuknamP.Playback.History;
using VuknamP.Playback.Ordering;
using VuknamP.Playback.Picking;
using VuknamP.Playback.Playlists;
using VuknamP.Playback.Queueing;

namespace VuknamP.Playback.Selection;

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
    /// Usklađuje stanje posle izmene skupa plejlisti (vidi <see cref="PlaybackCycles.Reconcile"/>).
    /// Queue i istorija ne zavise od plejlisti, a krediti se usklađuju sami pri sledećem izboru.
    /// </summary>
    public TrackSelectionState Reconcile(PlaylistSet playlists)
    {
        ArgumentNullException.ThrowIfNull(playlists);

        var cycles = Cycles.Reconcile(playlists);
        return ReferenceEquals(cycles, Cycles) ? this : this with { Cycles = cycles };
    }
}
