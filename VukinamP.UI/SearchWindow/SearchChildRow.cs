using VukinamP.Sources.FileSearch;

namespace VukinamP.UI.SearchWindow;

/// <summary>Stavka iz otvorenog foldera u listi pretrage (uvučena za <see cref="Depth"/> nivoa).</summary>
public sealed class SearchChildRow(FileSearchItem item, int depth)
{
    public FileSearchItem Item { get; } = item;

    /// <summary>Nivo uvlačenja: 1 za sadržaj foldera iz rezultata, 2 za sadržaj podfoldera…</summary>
    public int Depth { get; } = depth;

    /// <summary>Da li je i ovaj folder otvoren.</summary>
    public bool IsExpanded { get; internal set; }

    /// <summary>Red liste napravljen za ovu stavku (pravi ga prozor, jednom).</summary>
    public object? View { get; set; }
}
