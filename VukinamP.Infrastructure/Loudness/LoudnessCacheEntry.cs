using VukinamP.Core.Loudness;

namespace VukinamP.Infrastructure.Loudness;

/// <summary>
/// Jedan izmeren fajl u kešu glasnoće. Nepromenljiv: korišćenje pravi novu instancu sa novim
/// <see cref="LastUsed"/>, pa upis na disk sme da čita snimak sa druge niti.
/// </summary>
/// <param name="Path">Puna putanja fajla (ključ keša, bez razlike velikih i malih slova).</param>
/// <param name="Identity">Veličina i vreme izmene fajla u trenutku merenja.</param>
/// <param name="Loudness">Izmerena glasnoća.</param>
/// <param name="LastUsed">Kad je unos poslednji put korišćen; najduže nekorišćen se briše kad se keš napuni.</param>
internal sealed record LoudnessCacheEntry(string Path, FileIdentity Identity, TrackLoudness Loudness, DateTimeOffset LastUsed);
