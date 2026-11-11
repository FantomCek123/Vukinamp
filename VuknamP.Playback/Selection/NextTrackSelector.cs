using VuknamP.Core.Playlists;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Ordering;
using VuknamP.Playback.Playlists;

namespace VuknamP.Playback.Selection;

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

        var auto = _autoSelector.SelectNext(
            new AutoTrackRequest(request.Playlists, request.Weights, state.Cycles, state.Credits, request.Modes),
            options);

        var afterAuto = state with { Cycles = auto.Cycles, Credits = auto.Credits };

        return auto.Track is { } track
            ? TrackSelection.NewTrack(track, TrackSelectionSource.Auto, afterAuto)
            : TrackSelection.Nothing(afterAuto);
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

        var consumed = state with
        {
            Queue = state.Queue.Remove(track.Id),
            Cycles = state.Cycles.MarkPlayed(track.Id, playlists, fromPlaylist),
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
