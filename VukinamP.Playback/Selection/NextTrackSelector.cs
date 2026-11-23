using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Selection;

/// <summary>
/// Izbor pesme za Next, Prev i ručno puštanje. Za Next redom: queue, istorija unapred (posle Prev),
/// pa automatski izbor (<see cref="AutoTrackSelector"/>). Selector nema stanje: novo stanje je u rezultatu.
/// </summary>
/// <remarks>
/// <para>
/// Ručno dodata pesma (queue) ima prednost i nad istorijom unapred. Kad dođe na red, računa se kao odsvirana
/// u svim plejlistama u kojima je, ali ne pomera sidro rednog redosleda, pa redni redosled plejliste ne preskače.
/// </para>
/// <para>
/// Svaka nova pesma (queue, automatski ili ručni izbor) upisuje se u istoriju posle trenutne i briše deo istorije
/// unapred, kao u pregledaču. Kretanje kroz istoriju (Prev i Next posle Prev) ne menja cikluse ni kredite.
/// </para>
/// </remarks>
public sealed class NextTrackSelector
{
    private readonly AutoTrackSelector _autoSelector;

    public NextTrackSelector(AutoTrackSelector autoSelector)
    {
        ArgumentNullException.ThrowIfNull(autoSelector);
        _autoSelector = autoSelector;
    }

    /// <summary>
    /// Sledeća pesma (Next ili kraj trenutne pesme). <see cref="TrackSelectionSource.None"/> znači da plejer staje:
    /// queue je prazan, nema istorije unapred, a automatski izbor nema pesmu (sve odsvirano bez Repeat-a).
    /// </summary>
    public TrackSelection SelectNext(NextTrackRequest request, TrackOrderOptions options)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);
        Validate(request);

        var state = request.State;

        if (state.Queue.First is { } queued)
        {
            var consumed = state with
            {
                Queue = state.Queue.RemoveFirst(),
                Cycles = state.Cycles.MarkPlayed(queued.Id, request.Playlists),
            };

            return TrackSelection.NewTrack(queued, TrackSelectionSource.Queue, consumed);
        }

        if (state.History.CanGoForward)
        {
            return TrackSelection.FromHistory(
                TrackSelectionSource.HistoryForward,
                state with { History = state.History.MoveForward() });
        }

        // Izbor određen pre dodavanja pesama u queue ima prednost, ako pesma još nije odsvirana u svojoj plejlisti.
        if (TryUsePlan(request) is { } planned)
        {
            return planned;
        }

        var auto = _autoSelector.SelectNext(
            new AutoTrackRequest(request.Playlists, request.Weights, state.Cycles, state.Credits, request.Modes),
            options);

        var afterAuto = state with { Cycles = auto.Cycles, Credits = auto.Credits, Planned = null };

        return auto is { Track: { } track, PlaylistId: { } playlistId }
            ? TrackSelection.NewTrack(track, TrackSelectionSource.Auto, afterAuto, new PlannedTrack(track.Id, playlistId, auto.Credits))
            : TrackSelection.Nothing(afterAuto);
    }

    /// <summary>
    /// Pamti automatski izbor koji bi sada došao (ako ga stanje već nema), da ostane sledeći posle pesama koje korisnik
    /// dodaje u queue. Kontroler ovo zove kad queue dobije prvu pesmu. Bez istorije unapred i bez izbora ne menja ništa.
    /// </summary>
    /// <param name="request">Trenutni zahtev; queue u njemu se ne gleda.</param>
    /// <param name="options">Opcije redosleda.</param>
    /// <param name="known">Izbor već napravljen unapred (pesma učitana pre kraja trenutne), ako postoji; tada se ne bira ponovo.</param>
    public TrackSelectionState Plan(NextTrackRequest request, TrackOrderOptions options, PlannedTrack? known = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);
        Validate(request);

        var state = request.State;
        if (state.Planned is not null || state.History.CanGoForward)
        {
            return state;
        }

        if (known is not null)
        {
            return state with { Planned = known };
        }

        var auto = _autoSelector.SelectNext(
            new AutoTrackRequest(request.Playlists, request.Weights, state.Cycles, state.Credits, request.Modes),
            options);

        return auto is { Track: { } track, PlaylistId: { } playlistId }
            ? state with { Planned = new PlannedTrack(track.Id, playlistId, auto.Credits) }
            : state;
    }

    private static TrackSelection? TryUsePlan(NextTrackRequest request)
    {
        var state = request.State;
        if (state.Planned is not { } plan ||
            !request.Playlists.TryGet(plan.PlaylistId, out var playlist) ||
            !playlist.TryGetTrack(plan.TrackId, out var track) ||
            state.Cycles.GetCycle(plan.PlaylistId).IsPlayed(plan.TrackId))
        {
            return null;
        }

        var consumed = state with
        {
            Cycles = state.Cycles.MarkPlayed(track.Id, request.Playlists, pickedFrom: plan.PlaylistId),
            Credits = plan.CreditsAfter,
            Planned = null,
        };

        return TrackSelection.NewTrack(track, TrackSelectionSource.Auto, consumed, plan);
    }

    /// <summary>
    /// Prethodna pesma iz istorije (Prev). <see cref="TrackSelectionSource.None"/> kad pre trenutne nema ničega;
    /// tada kontroler može da pusti trenutnu pesmu ispočetka.
    /// </summary>
    public static TrackSelection SelectPrevious(TrackSelectionState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return state.History.CanGoBack
            ? TrackSelection.FromHistory(TrackSelectionSource.HistoryBack, state with { History = state.History.MoveBack() })
            : TrackSelection.Nothing(state);
    }

    /// <summary>
    /// Pesma koju je korisnik sam izabrao. Računa se kao odsvirana u svim plejlistama u kojima je, a ako je izabrana
    /// iz plejliste (<paramref name="fromPlaylist"/>), postaje sidro te plejliste, pa redni redosled nastavlja posle nje.
    /// Ako je pesma bila u queue-u, uklanja se odatle, da se ne bi čula dvaput.
    /// </summary>
    /// <param name="playlists">Trenutni skup plejlisti.</param>
    /// <param name="state">Stanje izbora.</param>
    /// <param name="track">Izabrana pesma; ne mora da bude ni u jednoj plejlisti.</param>
    /// <param name="fromPlaylist">Plejlista u kojoj je pesma izabrana (dvoklik); null za pesmu spolja.</param>
    public static TrackSelection SelectTrack(
        PlaylistSet playlists,
        TrackSelectionState state,
        Track track,
        PlaylistId? fromPlaylist = null)
    {
        ArgumentNullException.ThrowIfNull(playlists);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(track);

        if (fromPlaylist is { } sourceId &&
            (!playlists.TryGet(sourceId, out var source) || !source.Contains(track.Id)))
        {
            throw new ArgumentException(
                $"Plejlista {sourceId} nije u skupu ili ne sadrži pesmu {track.Id}.", nameof(fromPlaylist));
        }

        // Ručni izbor menja tok puštanja, pa se plan iz vremena pre queue-a zaboravlja.
        var consumed = state with
        {
            Queue = state.Queue.Remove(track.Id),
            Cycles = state.Cycles.MarkPlayed(track.Id, playlists, fromPlaylist),
            Planned = null,
        };

        return TrackSelection.NewTrack(track, TrackSelectionSource.Manual, consumed);
    }

    private static void Validate(NextTrackRequest request)
    {
        ArgumentNullException.ThrowIfNull(request.Playlists, nameof(request));
        ArgumentNullException.ThrowIfNull(request.Weights, nameof(request));
        ArgumentNullException.ThrowIfNull(request.State, nameof(request));

        if (request.Weights.Count != request.Playlists.Count)
        {
            throw new ArgumentException(
                $"Broj težina ({request.Weights.Count}) ne odgovara broju plejlisti ({request.Playlists.Count}).",
                nameof(request));
        }
    }
}
