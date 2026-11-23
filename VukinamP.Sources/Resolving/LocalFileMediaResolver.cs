using VukinamP.Core.Media;

namespace VukinamP.Sources.Resolving;

/// <summary>
/// Lokalni fajl se pušta direktno sa svoje putanje. Da li fajl postoji i da li je podržan proverava engine pri
/// otvaranju, pa se to ne radi dvaput.
/// </summary>
public sealed class LocalFileMediaResolver : IMediaResolver
{
    public static LocalFileMediaResolver Instance { get; } = new();

    public bool CanResolve(MediaLocation location) => location is LocalFileLocation;

    public Task<PlayableMedia> ResolveAsync(MediaLocation location, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(location);
        cancellationToken.ThrowIfCancellationRequested();

        return location is LocalFileLocation file
            ? Task.FromResult(new PlayableMedia(file.Path))
            : throw new ArgumentException($"Lokacija '{location}' nije lokalni fajl.", nameof(location));
    }
}
