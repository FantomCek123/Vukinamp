namespace VukinamP.Sources.FileSearch;

/// <summary>
/// Filter pretrage fajlova, kao u meniju "Search" programa Everything. Podrazumevani filter je podešavanje
/// (<c>search.defaultFilter</c>, podrazumevano <see cref="Everything"/>).
/// </summary>
public enum FileSearchFilter
{
    /// <summary>Svi fajlovi i folderi.</summary>
    Everything,
    Audio,
    Compressed,
    Document,
    Executable,
    Folder,
    Picture,
    Video,
}
