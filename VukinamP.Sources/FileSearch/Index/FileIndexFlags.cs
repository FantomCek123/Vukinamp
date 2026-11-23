namespace VukinamP.Sources.FileSearch.Index;

/// <summary>Vrsta stavke indeksa.</summary>
[Flags]
internal enum FileIndexFlags : byte
{
    None = 0,
    Folder = 1,

    /// <summary>Koren (disk, ili folder zadat kao koren); uvek i folder.</summary>
    Root = 2,
}
