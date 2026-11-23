namespace VukinamP.Sources.FileSearch;

/// <summary>
/// Jedan rezultat pretrage, kako ga prikazuje lista (kolone Name, Path, Size, Date Modified).
/// </summary>
/// <param name="Name">Ime fajla ili foldera; za disk "C:".</param>
/// <param name="DirectoryPath">Folder u kome je ("C:" za stavke u korenu diska, kao u Everything-u); prazno za disk.</param>
/// <param name="IsFolder">Folder ili disk.</param>
/// <param name="IsDrive">Koren diska.</param>
/// <param name="Size">Veličina fajla u bajtovima; null za foldere i kad nije poznata.</param>
/// <param name="ModifiedUtc">Vreme poslednje izmene (UTC); null kad nije poznato.</param>
public sealed record FileSearchItem(
    string Name,
    string DirectoryPath,
    bool IsFolder,
    bool IsDrive,
    long? Size,
    DateTime? ModifiedUtc)
{
    private const char Separator = '\\';

    /// <summary>Puna putanja (disk sa kosom crtom: "C:\").</summary>
    public string FullPath
    {
        get
        {
            if (DirectoryPath.Length == 0)
            {
                return IsDrive && !Name.EndsWith(Separator) ? Name + Separator : Name;
            }

            return DirectoryPath.EndsWith(Separator) ? DirectoryPath + Name : DirectoryPath + Separator + Name;
        }
    }
}
