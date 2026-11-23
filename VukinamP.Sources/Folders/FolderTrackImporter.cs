using VukinamP.Core.Media;
using VukinamP.Core.Tracks;

namespace VukinamP.Sources.Folders;

/// <summary>
/// Pesme iz jednog foldera: samo fajlovi podržanih formata (<see cref="AudioFileTypes"/>) koji su direktno u njemu;
/// podfolderi se ignorišu. Poređane su po imenu fajla kao u Windows Exploreru.
/// </summary>
/// <remarks>
/// Čitanje foldera ide u pozadini (mrežni disk ume da bude spor) i može da se prekine. Skriveni i sistemski fajlovi
/// i fajlovi bez prava pristupa se preskaču. Pesme nemaju metapodatke; njih posle dodavanja čita
/// <c>TrackMetadataLoader</c>. Zajednički ulaz za fajlove i foldere je <c>LocalPathTrackImporter</c>.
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
        ValidatePath(folderPath);

        return Task.Run(() => Import(folderPath, cancellationToken), cancellationToken);
    }

    /// <summary>Isto kao <see cref="ImportAsync"/>, ali na niti pozivaoca (pozivalac je već u pozadini).</summary>
    internal static IReadOnlyList<Track> Import(string folderPath, CancellationToken cancellationToken)
    {
        ValidatePath(folderPath);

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

    private static void ValidatePath(string folderPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        if (!Path.IsPathFullyQualified(folderPath))
        {
            throw new ArgumentException($"Putanja foldera '{folderPath}' nije puna.", nameof(folderPath));
        }
    }
}
