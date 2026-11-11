using VuknamP.Core.Media;
using VuknamP.Core.Tracks;

namespace VuknamP.Sources.Folders;

/// <summary>
/// Pesme iz jednog foldera: samo fajlovi podržanih formata (<see cref="AudioFileTypes"/>) koji su direktno u njemu;
/// podfolderi se ignorišu. Poređane su po imenu fajla kao u Windows Exploreru.
/// </summary>
/// <remarks>
/// Čitanje foldera ide u pozadini (mrežni disk ume da bude spor) i može da se prekine. Skriveni i sistemski fajlovi
/// i fajlovi bez prava pristupa se preskaču. Metapodaci (naslov, izvođač, trajanje) dolaze u koraku 21, kada uvoz
/// postaje <c>ITrackImporter</c>.
/// </remarks>
public static class FolderTrackImporter
{
    private static readonly EnumerationOptions TopLevelFiles = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    /// <summary>Pesme iz foldera, po imenu fajla; prazan spisak ako podržanih fajlova nema.</summary>
    /// <param name="folderPath">Puna putanja foldera.</param>
    /// <param name="cancellationToken">Prekida čitanje foldera.</param>
    /// <exception cref="DirectoryNotFoundException">Folder ne postoji.</exception>
    /// <exception cref="UnauthorizedAccessException">Folder ne sme da se čita.</exception>
    public static Task<IReadOnlyList<Track>> ImportAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        if (!Path.IsPathFullyQualified(folderPath))
        {
            throw new ArgumentException($"Putanja foldera '{folderPath}' nije puna.", nameof(folderPath));
        }

        return Task.Run(() => Import(folderPath, cancellationToken), cancellationToken);
    }

    private static IReadOnlyList<Track> Import(string folderPath, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(folderPath))
        {
            throw new DirectoryNotFoundException($"Folder '{folderPath}' ne postoji.");
        }

        var files = new List<string>();
        foreach (var path in Directory.EnumerateFiles(folderPath, "*", TopLevelFiles))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (AudioFileTypes.IsSupported(path))
            {
                files.Add(path);
            }
        }

        files.Sort(NaturalFileNameComparer.Instance.CompareFileNames);
        return [.. files.Select(path => new Track(LocalFileLocation.FromPath(path)))];
    }
}
