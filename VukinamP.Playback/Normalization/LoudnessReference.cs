namespace VukinamP.Playback.Normalization;

/// <summary>
/// Pesma sa kojom se izjednačava sledeća: njena izmerena glasnoća (LUFS) i izložilac ispravke
/// (<see cref="LoudnessMatcher"/>), pa se zna kako se ona čuje na bilo kom položaju slajdera.
/// </summary>
/// <param name="Loudness">Izmerena integrisana glasnoća pesme, u LUFS.</param>
/// <param name="Exponent">Izložilac ispravke te pesme (1: bez ispravke).</param>
public sealed record LoudnessReference(double Loudness, double Exponent);
