using VukinamP.Core.Importing;

namespace VukinamP.Sources.Importing;

/// <summary>
/// Jedan uvoznik za sve izvore: izvor ide prvom uvozniku koji zna za njega (<see cref="ITrackImporter.CanImport"/>),
/// a izvor za koji niko ne zna se prijavljuje kao <see cref="TrackImportProblem.Unsupported"/>. Nov izvor (YouTube,
/// korak 23) je nov član lanca u composition root-u.
/// </summary>
public sealed class TrackImporterChain : ITrackImporter
{
    private readonly ITrackImporter[] _importers;

    public TrackImporterChain(IEnumerable<ITrackImporter> importers)
    {
        ArgumentNullException.ThrowIfNull(importers);

        _importers = [.. importers];
        if (_importers.Any(importer => importer is null))
        {
            throw new ArgumentException("Lanac uvoznika ne sme da sadrži null.", nameof(importers));
        }
    }

    public bool CanImport(string source) => Find(source) is not null;

    public Task<TrackImportResult> ImportAsync(string source, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        return Find(source) is { } importer
            ? importer.ImportAsync(source, cancellationToken)
            : Task.FromResult(TrackImportResult.Failed(source, TrackImportProblem.Unsupported));
    }

    private ITrackImporter? Find(string source) =>
        string.IsNullOrWhiteSpace(source) ? null : Array.Find(_importers, importer => importer.CanImport(source));
}
