namespace VuknamP.Playback.Selection;

/// <summary>Stanje dugmadi Shuffle i Repeat; važi za sve plejliste i pamti se u sesiji.</summary>
/// <param name="Shuffle">Pesma se bira nasumično iz plejliste koju je izabrao deficit metod; plejer nikad ne staje sam.</param>
/// <param name="Repeat">Važi kad je shuffle isključen: posle poslednje pesme sve kreće ispočetka, umesto da plejer stane.</param>
public readonly record struct PlaybackModes(bool Shuffle, bool Repeat);
