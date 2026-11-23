using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Selection;

/// <summary>Ulaz za izbor sledeće pesme: plejliste, težine iz krive, stanje izbora iz sesije i Shuffle/Repeat.</summary>
/// <param name="Playlists">Trenutni skup plejlisti (redosled tranzicije).</param>
/// <param name="Weights">Težina svake plejliste po redosledu skupa (iz krive tranzicije); broj mora da odgovara skupu.</param>
/// <param name="State">Stanje izbora; ciklusi moraju biti usklađeni sa skupom (<see cref="TrackSelectionState.Reconcile"/>).</param>
/// <param name="Modes">Shuffle i Repeat.</param>
public sealed record NextTrackRequest(
    PlaylistSet Playlists,
    IReadOnlyList<double> Weights,
    TrackSelectionState State,
    PlaybackModes Modes);
