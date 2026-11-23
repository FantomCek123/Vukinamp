using System.Drawing;

namespace VukinamP.UI.Skins;

/// <summary>
/// Boje listi pesama (plejlista i queue), kao u <c>pledit.txt</c> klasičnog Winamp skina: obične pesme, pesma koja
/// svira, pozadina i pozadina izabranih redova. Dodatne boje su za oznake koje Winamp nema.
/// </summary>
public sealed record ListStyle
{
    public required Color Background { get; init; }

    public required Color Text { get; init; }

    /// <summary>Pesma koja svira.</summary>
    public required Color CurrentText { get; init; }

    public required Color SelectedBackground { get; init; }

    /// <summary>Isprekidan okvir reda sa kursorom dok lista ima fokus.</summary>
    public required Color Caret { get; init; }

    /// <summary>Linija mesta umetanja pri prevlačenju.</summary>
    public required Color DropMarker { get; init; }

    /// <summary>Poruka u praznoj listi.</summary>
    public required Color Hint { get; init; }
}
