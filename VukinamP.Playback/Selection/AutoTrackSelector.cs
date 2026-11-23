using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Selection;

/// <summary>
/// Automatski izbor sledeće pesme: picker bira plejlistu (deficit metod), a politika redosleda pesmu u njoj.
/// Queue i istorija su iznad ovoga (NextTrackSelector); ovde se stiže tek kad njih nema.
/// </summary>
/// <remarks>
/// <para>
/// Repeat važi i sa shuffle-om i bez njega. Bez Repeat-a je dostupna samo plejlista koja ima neodsviranih pesama:
/// kad su plejliste sa težinom iscrpljene, picker uzima sledeću po redu koja ima pesme, a kad su sve pesme odsvirane,
/// izbora nema i plejer staje.
/// </para>
/// <para>
/// Uz Repeat i shuffle dostupna je svaka neprazna plejlista: iscrpljena odmah kreće nov ciklus (samo ona, sa novim
/// nasumičnim redosledom), pa težine iz tranzicije ostaju tačne i kad je jedna plejlista kraća. Uz Repeat bez shuffle-a,
/// kad su sve pesme odsvirane, svi ciklusi kreću ispočetka.
/// </para>
/// <para>
/// Izabrana pesma se odmah označava kao odsvirana (u svim plejlistama u kojima je). Neuspela pesma se zato
/// ne pokušava ponovo u istom ciklusu, već u sledećem. Selector nema stanje: novo stanje je u rezultatu.
/// </para>
/// </remarks>
public sealed class AutoTrackSelector
{
    private readonly IPlaylistPicker _picker;
    private readonly ITrackOrderPolicy _shufflePolicy;
    private readonly ITrackOrderPolicy _sequentialPolicy;

    public AutoTrackSelector(IPlaylistPicker picker, ITrackOrderPolicy shufflePolicy, ITrackOrderPolicy sequentialPolicy)
    {
        ArgumentNullException.ThrowIfNull(picker);
        ArgumentNullException.ThrowIfNull(shufflePolicy);
        ArgumentNullException.ThrowIfNull(sequentialPolicy);

        _picker = picker;
        _shufflePolicy = shufflePolicy;
        _sequentialPolicy = sequentialPolicy;
    }

    public AutoTrackSelection SelectNext(AutoTrackRequest request, TrackOrderOptions options)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);
        Validate(request);

        var policy = request.Modes.Shuffle ? _shufflePolicy : _sequentialPolicy;
        var selection = TrySelect(request, policy, options, restartedAll: false);

        if (selection.HasTrack || !ShouldRestartAll(request))
        {
            return selection;
        }

        var restarted = request with { Cycles = request.Cycles.RestartAll(), Credits = selection.Credits };
        return TrySelect(restarted, policy, options, restartedAll: true);
    }

    private AutoTrackSelection TrySelect(
        AutoTrackRequest request,
        ITrackOrderPolicy policy,
        TrackOrderOptions options,
        bool restartedAll)
    {
        var playlists = request.Playlists;
        var cycles = request.Cycles;

        var candidates = new PlaylistCandidate[playlists.Count];
        for (var i = 0; i < playlists.Count; i++)
        {
            var playlist = playlists[i];
            var cycle = cycles.GetCycle(playlist.Id);

            // Bez Repeat-a ni shuffle ne kreće nov ciklus: iscrpljena plejlista nije dostupna.
            var available = policy.CanPick(playlist, cycle) && (request.Modes.Repeat || cycle.HasUnplayed(playlist));
            candidates[i] = new PlaylistCandidate(playlist.Id, request.Weights[i], available);
        }

        var pick = _picker.Pick(candidates, request.Credits);
        if (!pick.HasSelection)
        {
            return AutoTrackSelection.Nothing(cycles, pick.Credits);
        }

        var selected = playlists[pick.SelectedIndex];
        var order = policy.Pick(selected, cycles.GetCycle(selected.Id), cycles.Recent, options);
        if (order.Track is not { } track)
        {
            throw new InvalidOperationException(
                $"Politika redosleda je prijavila plejlistu {selected.Id} kao dostupnu, a nije izabrala pesmu.");
        }

        if (order.StartsNewCycle)
        {
            cycles = cycles.RestartCycle(selected.Id);
        }

        cycles = cycles.MarkPlayed(track.Id, playlists, pickedFrom: selected.Id);
        return AutoTrackSelection.Selected(track, selected.Id, pick.Kind, restartedAll, cycles, pick.Credits);
    }

    // Uz shuffle iscrpljena plejlista sama kreće nov ciklus, pa je restart svih potreban samo bez njega,
    // i samo ako ima šta da se pusti.
    private static bool ShouldRestartAll(AutoTrackRequest request) =>
        !request.Modes.Shuffle &&
        request.Modes.Repeat &&
        request.Playlists.Playlists.Any(playlist => !playlist.IsEmpty);

    private static void Validate(AutoTrackRequest request)
    {
        ArgumentNullException.ThrowIfNull(request.Playlists, nameof(request));
        ArgumentNullException.ThrowIfNull(request.Weights, nameof(request));
        ArgumentNullException.ThrowIfNull(request.Cycles, nameof(request));
        ArgumentNullException.ThrowIfNull(request.Credits, nameof(request));

        if (request.Weights.Count != request.Playlists.Count)
        {
            throw new ArgumentException(
                $"Broj težina ({request.Weights.Count}) ne odgovara broju plejlisti ({request.Playlists.Count}).",
                nameof(request));
        }
    }
}
