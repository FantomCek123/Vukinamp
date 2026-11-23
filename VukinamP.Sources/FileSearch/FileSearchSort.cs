namespace VukinamP.Sources.FileSearch;

/// <summary>Redosled rezultata: kolona i smer.</summary>
public readonly record struct FileSearchSort(FileSearchSortColumn Column, bool Descending)
{
    /// <summary>Po imenu, rastuće (najbrže i u Everything-u i u sopstvenom indeksu).</summary>
    public static FileSearchSort Default { get; } = new(FileSearchSortColumn.Name, Descending: false);
}
