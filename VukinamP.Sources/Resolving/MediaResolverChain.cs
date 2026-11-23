using VukinamP.Core.Media;

namespace VukinamP.Sources.Resolving;

/// <summary>
/// Skup resolvera, po jedan za svaku vrstu izvora: lokaciju razrešava prvi koji zna za nju.
/// Nov izvor (npr. YouTube u koraku 23) samo dodaje svoj resolver u spisak.
/// </summary>
public sealed class MediaResolverChain : IMediaResolver
{
    private readonly IReadOnlyList<IMediaResolver> _resolvers;

    public MediaResolverChain(IEnumerable<IMediaResolver> resolvers)
    {
        ArgumentNullException.ThrowIfNull(resolvers);

        _resolvers = [.. resolvers];
        if (_resolvers.Any(resolver => resolver is null))
        {
            throw new ArgumentException("Spisak resolvera ne sme da sadrži null.", nameof(resolvers));
        }
    }

    /// <summary>Najveće dodatno vreme pripreme među resolverima (lanac ne zna unapred koja će pesma biti sledeća).</summary>
    public TimeSpan PreparationLeadTime => _resolvers.Count == 0 ? TimeSpan.Zero : _resolvers.Max(resolver => resolver.PreparationLeadTime);

    public bool CanResolve(MediaLocation location) => Find(location) is not null;

    /// <exception cref="MediaOpenException">Nijedan resolver ne zna za tu vrstu lokacije, ili resolver nije uspeo.</exception>
    public Task<PlayableMedia> ResolveAsync(MediaLocation location, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(location);

        return Find(location) is { } resolver
            ? resolver.ResolveAsync(location, cancellationToken)
            : Task.FromException<PlayableMedia>(
                new MediaOpenException($"Pesma '{location}' je iz izvora koji ovaj plejer još ne podržava.", MediaOpenError.Unavailable));
    }

    private IMediaResolver? Find(MediaLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);

        foreach (var resolver in _resolvers)
        {
            if (resolver.CanResolve(location))
            {
                return resolver;
            }
        }

        return null;
    }
}
