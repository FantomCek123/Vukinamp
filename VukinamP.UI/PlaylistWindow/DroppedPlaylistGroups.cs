namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Nove plejliste od onoga što je prevučeno na prazan deo trake sa karticama (zahtev korisnika): svaki folder postaje
/// plejlista sa imenom foldera, a fajlovi i linkovi prevučeni uz njih jedna plejlista sa imenom foldera prvog fajla
/// (samo linkovi: <see cref="LinksPlaylistName"/>). Redosled je redosled prevlačenja, fajlovi i linkovi na kraju.
/// </summary>
public static class DroppedPlaylistGroups
{
    /// <summary>Ime plejliste kad su prevučeni samo linkovi (YouTube).</summary>
    public const string LinksPlaylistName = "YouTube";

    private static readonly char[] DirectorySeparators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    /// <param name="paths">Prevučene putanje i linkovi.</param>
    /// <param name="isDirectory">Da li je putanja postojeći folder (u testovima zamena za <see cref="Directory.Exists(string)"/>).</param>
    public static IReadOnlyList<DroppedPlaylistGroup> Create(IReadOnlyList<string> paths, Func<string, bool> isDirectory)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(isDirectory);

        var groups = new List<DroppedPlaylistGroup>();
        var rest = new List<string>();
        foreach (var path in paths.Where(path => !string.IsNullOrWhiteSpace(path)))
        {
            if (Path.IsPathFullyQualified(path) && isDirectory(path))
            {
                groups.Add(new DroppedPlaylistGroup(GetFolderName(path), [path]));
            }
            else
            {
                rest.Add(path);
            }
        }

        if (rest.Count > 0)
        {
            var firstFile = rest.FirstOrDefault(Path.IsPathFullyQualified);
            var name = firstFile is not null && Path.GetDirectoryName(firstFile) is { Length: > 0 } folder
                ? GetFolderName(folder)
                : LinksPlaylistName;
            groups.Add(new DroppedPlaylistGroup(name, rest));
        }

        return groups;
    }

    /// <summary>Ime foldera; za koren diska oznaka diska ("D:").</summary>
    public static string GetFolderName(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        var trimmed = folder.TrimEnd(DirectorySeparators);
        var name = Path.GetFileName(trimmed);
        return name.Length > 0 ? name : trimmed;
    }
}
