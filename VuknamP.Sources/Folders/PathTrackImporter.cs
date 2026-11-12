using VuknamP.Core.Media;
using VuknamP.Core.Tracks;

namespace VuknamP.Sources.Folders;

/// <summary>
/// Pesme iz spiska putanja (prevlačenje iz Explorera, dijalog "Add"): podržani fajlovi kao pesme, folderi po pravilu
/// foldera (pesme direktno u njemu, bez podfoldera). Putanje se obrađuju po prirodnom redosledu imena, kao u Exploreru;
/// nepodržani fajlovi se preskaču, a folder koji ne može da se pročita se prijavljuje u rezultatu.
/// </summary>
public static class PathTrackImporter
{
    public static async Task<PathImportResult> ImportAsync(IEnumerable<string> paths, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var ordered = paths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(Comparer<string>.Create(NaturalFileNameComparer.Instance.CompareFileNames))
            .ToList();

        var tracks = new List<Track>();
        var unreadable = new List<string>();
        foreach (var path in ordered)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (File.Exists(path))
            {
                if (AudioFileTypes.IsSupported(path))
                {
                    tracks.Add(new Track(LocalFileLocation.FromPath(path)));
                }
            }
            else if (Directory.Exists(path))
            {
                try
                {
                    tracks.AddRange(await FolderTrackImporter.ImportAsync(path, cancellationToken).ConfigureAwait(false));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    unreadable.Add(path);
                }
            }
        }

        return new PathImportResult(tracks, unreadable);
    }
}
