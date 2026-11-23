namespace VukinamP.Core.Media;

/// <summary>
/// Priprema pesmu unapred, pre nego što zatreba (npr. YouTube video dodat dok nešto drugo svira se odmah skida u keš),
/// pa kasnije kreće bez čekanja. Ne baca izuzetak: neuspeh se ponovi kad pesma zaista zatreba.
/// </summary>
public interface IMediaPrefetcher
{
    void Prefetch(MediaLocation location);
}
