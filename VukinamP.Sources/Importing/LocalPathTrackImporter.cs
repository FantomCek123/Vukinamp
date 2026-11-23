using VukinamP.Core.Importing;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.Sources.Folders;

namespace VukinamP.Sources.Importing;

/// <summary>
/// Lokalna putanja: fajl podržanog formata je jedna pesma, a folder daje pesme direktno u njemu, bez podfoldera
/// (<see cref="FolderTrackImporter"/>). Disk se čita u pozadini.
/// </summary>
public sealed class LocalPathTrackImporter : ITrackImporter
{
    public static LocalPathTrackImporter Instance { get; } = new();

    /// <summary>Puna lokalna ili mrežna (UNC) putanja; URL-ovi i relativne putanje nisu.</summary>
    public bool CanImport(string source) =>
        !string.IsNullOrWhiteSpace(source) && Path.IsPathFullyQualified(source);

    public Task<TrackImportResult> ImportAsync(string source, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        if (!CanImport(source))
        {
            return Task.FromResult(TrackImportResult.Failed(source, TrackImportProblem.Unsupported));
        }

        return Task.Run(() => Import(source, cancellationToken), cancellationToken);
    }

    private static TrackImportResult Import(string path, CancellationToken cancellationToken)
    {
        if (File.Exists(path))
        {
            return AudioFileTypes.IsSupported(path)
                ? TrackImportResult.FromTracks([new Track(LocalFileLocation.FromPath(path))])
                : TrackImportResult.Failed(path, TrackImportProblem.Unsupported);
        }

        if (!Directory.Exists(path))
        {
            return TrackImportResult.Failed(path, TrackImportProblem.NotFound);
        }

        try
        {
            return TrackImportResult.FromTracks(FolderTrackImporter.Import(path, cancellationToken));
        }
        catch (DirectoryNotFoundException)
        {
            // Folder je nestao posle provere.
            return TrackImportResult.Failed(path, TrackImportProblem.NotFound);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return TrackImportResult.Failed(path, TrackImportProblem.Unreadable);
        }
    }
}
