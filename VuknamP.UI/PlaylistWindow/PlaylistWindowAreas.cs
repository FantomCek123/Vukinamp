using System.Drawing;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>Raspored prozora plejliste za jednu veličinu, u pikselima skina.</summary>
public sealed record PlaylistWindowAreas
{
    public required Rectangle TitleBar { get; init; }

    public required Rectangle CloseButton { get; init; }

    public required Rectangle Tabs { get; init; }

    /// <summary>Polje filtera plejliste (sa okvirom), između kartica i liste.</summary>
    public required Rectangle Filter { get; init; }

    /// <summary>Dugme za sortiranje, u istom redu desno od filtera.</summary>
    public required Rectangle SortButton { get; init; }

    /// <summary>Lista pesama izabrane plejliste (sa okvirom).</summary>
    public required Rectangle List { get; init; }

    /// <summary>Natpis iznad reda za puštanje.</summary>
    public required Rectangle QueueHeader { get; init; }

    public required Rectangle ClearQueueButton { get; init; }

    /// <summary>Lista reda za puštanje (sa okvirom).</summary>
    public required Rectangle Queue { get; init; }

    public required Rectangle AddButton { get; init; }

    public required Rectangle RemoveButton { get; init; }

    public required Rectangle EnqueueButton { get; init; }

    public required Rectangle ListMenuButton { get; init; }

    /// <summary>Zbirni red (broj i trajanje), desno od dugmadi.</summary>
    public required Rectangle Summary { get; init; }
}
