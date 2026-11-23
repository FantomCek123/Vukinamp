using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Selection;

/// <summary>Ulaz za automatski izbor sledeće pesme: plejliste, težine iz krive i stanje izbora iz sesije.</summary>
/// <param name="Playlists">Trenutni skup plejlisti (redosled tranzicije).</param>
/// <param name="Weights">Težina svake plejliste po redosledu skupa (iz krive tranzicije); broj mora da odgovara skupu.</param>
/// <param name="Cycles">Ciklusi plejlisti i nedavne pesme; moraju biti usklađeni sa skupom (<see cref="PlaybackCycles.Reconcile"/>).</param>
/// <param name="Credits">Krediti deficit metoda.</param>
/// <param name="Modes">Shuffle i Repeat.</param>
public sealed record AutoTrackRequest(
    PlaylistSet Playlists,
    IReadOnlyList<double> Weights,
    PlaybackCycles Cycles,
    PlaylistCredits Credits,
    PlaybackModes Modes);
