using System.Drawing;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Geometrija liste koja crta samo vidljive redove (virtuelna lista): prvi vidljivi red, red ispod tačke, mesto
/// umetanja pri prevlačenju i klizač trake za pomeranje. Sve u pikselima skina; čiste funkcije nad stanjem.
/// </summary>
public sealed class ListViewport
{
    /// <summary>Najmanja visina klizača, da se uvek može uhvatiti i kod veoma duge liste.</summary>
    public const int MinThumbHeight = 8;

    public ListViewport(int rowHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rowHeight, 1);

        RowHeight = rowHeight;
    }

    public int RowHeight { get; }

    public int ItemCount { get; private set; }

    public int ViewportHeight { get; private set; }

    /// <summary>Prvi (delimično ili potpuno) vidljiv red.</summary>
    public int FirstRow { get; private set; }

    /// <summary>Redovi koji staju u celini.</summary>
    public int FullRows => ViewportHeight / RowHeight;

    /// <summary>Redovi koje treba nacrtati: i poslednji, delimično vidljiv.</summary>
    public int DrawnRows => (ViewportHeight + RowHeight - 1) / RowHeight;

    public int MaxFirstRow => Math.Max(0, ItemCount - FullRows);

    public bool NeedsScrollBar => ItemCount > FullRows;

    /// <summary>Postavlja broj redova i visinu; prvi red se ograničava na dozvoljeni opseg.</summary>
    public void Configure(int itemCount, int viewportHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);
        ArgumentOutOfRangeException.ThrowIfNegative(viewportHeight);

        ItemCount = itemCount;
        ViewportHeight = viewportHeight;
        FirstRow = Math.Clamp(FirstRow, 0, MaxFirstRow);
    }

    public void ScrollTo(int firstRow) => FirstRow = Math.Clamp(firstRow, 0, MaxFirstRow);

    public void ScrollBy(int rows) => ScrollTo(FirstRow + rows);

    /// <summary>Pomera listu najmanje koliko treba da red bude u celini vidljiv.</summary>
    public void EnsureVisible(int index)
    {
        if (index < 0 || index >= ItemCount)
        {
            return;
        }

        if (index < FirstRow)
        {
            ScrollTo(index);
        }
        else if (index >= FirstRow + FullRows)
        {
            ScrollTo(index - FullRows + 1);
        }
    }

    /// <summary>Granice reda u listi (y od vrha prikaza); red ne mora da bude vidljiv.</summary>
    public Rectangle GetRowBounds(int index, int width) => new(0, (index - FirstRow) * RowHeight, width, RowHeight);

    /// <summary>Red na visini <paramref name="y"/> ili -1 kad je tu prazan prostor.</summary>
    public int RowAt(int y)
    {
        if (y < 0 || y >= ViewportHeight)
        {
            return -1;
        }

        var index = FirstRow + (y / RowHeight);
        return index < ItemCount ? index : -1;
    }

    /// <summary>
    /// Mesto umetanja pri prevlačenju: granica reda najbliža visini <paramref name="y"/>, 0 do <see cref="ItemCount"/>
    /// (ItemCount je iza poslednjeg reda).
    /// </summary>
    public int InsertIndexAt(int y) => Math.Clamp(FirstRow + ((y + (RowHeight / 2)) / RowHeight), 0, ItemCount);

    /// <summary>Klizač u traci <paramref name="track"/>; null kad traka nije potrebna.</summary>
    public Rectangle? GetThumb(Rectangle track)
    {
        if (!NeedsScrollBar || track.Height <= 0)
        {
            return null;
        }

        var height = Math.Clamp((int)((long)track.Height * FullRows / ItemCount), Math.Min(MinThumbHeight, track.Height), track.Height);
        var travel = track.Height - height;
        var top = MaxFirstRow == 0 ? 0 : (int)Math.Round((double)travel * FirstRow / MaxFirstRow);
        return new Rectangle(track.X, track.Y + top, track.Width, height);
    }

    /// <summary>Prvi red kad je vrh klizača (visine <paramref name="thumbHeight"/>) na visini <paramref name="thumbTop"/> u traci.</summary>
    public int FirstRowFromThumbTop(Rectangle track, int thumbHeight, int thumbTop)
    {
        var travel = track.Height - thumbHeight;
        if (travel <= 0)
        {
            return 0;
        }

        var fraction = Math.Clamp((double)(thumbTop - track.Y) / travel, 0, 1);
        return (int)Math.Round(fraction * MaxFirstRow);
    }
}
