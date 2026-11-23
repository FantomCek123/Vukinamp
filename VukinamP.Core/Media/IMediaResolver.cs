namespace VukinamP.Core.Media;

/// <summary>
/// Pretvara lokaciju pesme u nešto što engine može da pusti, u trenutku puštanja (lokalna putanja, fajl iz
/// YouTube keša). Nov izvor dodaje svoj resolver; engine i kontroler se ne menjaju.
/// </summary>
public interface IMediaResolver
{
    /// <summary>
    /// Koliko ranije od uobičajenog kontroler treba da počne pripremu sledeće pesme, jer priprema traje (YouTube
    /// pesma se prvo skida). Lokalni fajl ne treba ništa dodatno.
    /// </summary>
    TimeSpan PreparationLeadTime => TimeSpan.Zero;

    /// <summary>Da li ovaj resolver zna za tu vrstu lokacije.</summary>
    bool CanResolve(MediaLocation location);

    /// <summary>Priprema pesmu za puštanje (može da traje, npr. skidanje).</summary>
    /// <exception cref="MediaOpenException">Pesma ne može da se pripremi.</exception>
    Task<PlayableMedia> ResolveAsync(MediaLocation location, CancellationToken cancellationToken = default);
}
