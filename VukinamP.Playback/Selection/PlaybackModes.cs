namespace VukinamP.Playback.Selection;

/// <summary>Stanje dugmadi Shuffle i Repeat; važi za sve plejliste i pamti se u sesiji.</summary>
/// <param name="Shuffle">Pesma se bira nasumično iz plejliste koju je izabrao deficit metod, bez ponavljanja do kraja ciklusa.</param>
/// <param name="Repeat">
/// Važi i sa shuffle-om i bez njega: kad sve pesme odsviraju, kreće nov prolaz (uz shuffle sa novim nasumičnim
/// redosledom) i plejer ide u krug. Bez Repeat-a plejer tada staje.
/// </param>
public readonly record struct PlaybackModes(bool Shuffle, bool Repeat);
