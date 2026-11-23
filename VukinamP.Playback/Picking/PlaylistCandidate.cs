using VukinamP.Core.Playlists;

namespace VukinamP.Playback.Picking;

/// <summary>
/// Jedna plejlista kao kandidat za izbor: težina iz krive tranzicije i da li trenutno ima pesmu za puštanje.
/// Kandidati se prosleđuju po redosledu skupa plejlisti (redosled tranzicije).
/// </summary>
/// <param name="Id">Plejlista.</param>
/// <param name="Weight">Težina iz krive tranzicije (≥ 0).</param>
/// <param name="IsAvailable">False za praznu ili iscrpljenu plejlistu; njena težina se raspoređuje na ostale.</param>
public readonly record struct PlaylistCandidate(PlaylistId Id, double Weight, bool IsAvailable);
