using VukinamP.Core.Tracks;

namespace VukinamP.Core.Importing;

public static class TrackImporterExtensions
{
    /// <summary>
    /// Uvozi više izvora redom (npr. prevučeni fajlovi i folderi) i spaja rezultate. Prazni i ponovljeni izvori se
    /// preskaču, a ista pesma iz dva izvora (isti <see cref="TrackId"/>, npr. putanja sa drugim velikim slovima) ostaje
    /// jednom, na prvom mestu.
    /// </summary>
    public static async Task<TrackImportResult> ImportAsync(
        this ITrackImporter importer,
        IEnumerable<string> sources,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(importer);
        ArgumentNullException.ThrowIfNull(sources);

        // Izvori se porede tačno: kod URL-ova velika slova mogu da znače drugi video; putanje spaja TrackId.
        var seenSources = new HashSet<string>(StringComparer.Ordinal);
        var seenTracks = new HashSet<TrackId>();
        var tracks = new List<Track>();
        var issues = new List<TrackImportIssue>();

        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source) || !seenSources.Add(source))
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();

            var result = await importer.ImportAsync(source, cancellationToken).ConfigureAwait(false);
            tracks.AddRange(result.Tracks.Where(track => seenTracks.Add(track.Id)));
            issues.AddRange(result.Issues);
        }

        return new TrackImportResult(tracks, issues);
    }
}
