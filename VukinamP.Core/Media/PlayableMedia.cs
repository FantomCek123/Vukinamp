namespace VukinamP.Core.Media;

/// <summary>
/// Pesma spremna za puštanje: lokalni fajl koji engine otvara. Lokalna pesma je to već, a YouTube pesma postaje to
/// kad se skine u keš (<see cref="IMediaResolver"/>).
/// </summary>
public sealed record PlayableMedia
{
    public PlayableMedia(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!Path.IsPathFullyQualified(filePath))
        {
            throw new ArgumentException($"Putanja '{filePath}' nije puna.", nameof(filePath));
        }

        FilePath = filePath;
    }

    /// <summary>Puna putanja fajla.</summary>
    public string FilePath { get; }
}
