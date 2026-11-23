using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Media;

namespace VukinamP.Infrastructure.Playlists.M3u;

/// <summary>
/// Lokalni fajl u M3U: pune i relativne putanje i file:/// URI-ji.
/// Pri upisu važi Winamp pravilo: relativno ako je fajl u folderu plejliste ili podfolderu, inače puna putanja.
/// </summary>
public sealed class LocalFileM3uCodec : IM3uLocationCodec
{
    private const string UrlSchemeMarker = "://";

    public bool TryParse(string entry, string baseDirectory, [NotNullWhen(true)] out MediaLocation? location)
    {
        location = null;

        var path = entry;
        if (entry.Contains(UrlSchemeMarker, StringComparison.Ordinal))
        {
            // Od URL-ova prihvata samo file:/// (tako piše npr. VLC); ostalo nije lokalni fajl.
            if (!Uri.TryCreate(entry, UriKind.Absolute, out var uri) || !uri.IsFile)
            {
                return false;
            }

            path = uri.LocalPath;
        }

        try
        {
            location = LocalFileLocation.FromPath(path, baseDirectory);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    public bool TryFormat(MediaLocation location, string baseDirectory, [NotNullWhen(true)] out string? entry)
    {
        if (location is not LocalFileLocation fileLocation)
        {
            entry = null;
            return false;
        }

        // Relativno samo unutar foldera plejliste, da folder sa plejlistom i muzikom može da se premesti zajedno.
        entry = IsInsideDirectory(fileLocation.Path, baseDirectory)
            ? Path.GetRelativePath(baseDirectory, fileLocation.Path)
            : fileLocation.Path;
        return true;
    }

    private static bool IsInsideDirectory(string filePath, string directory)
    {
        var fullDirectory = Path.GetFullPath(directory);
        // Separator na kraju sprečava da "C:\Music" prihvati "C:\MusicOld\a.mp3"; koren diska ga već ima.
        var prefix = Path.EndsInDirectorySeparator(fullDirectory)
            ? fullDirectory
            : fullDirectory + Path.DirectorySeparatorChar;

        return filePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
