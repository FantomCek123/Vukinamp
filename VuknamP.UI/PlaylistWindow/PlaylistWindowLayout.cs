using System.Drawing;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>
/// Raspored prozora plejliste u pikselima skina, u funkciji veličine prozora: naslovna traka, kartice plejlisti,
/// polje filtera (korak 31b), lista pesama (rastegljiva), queue (samo kad je uključen, stalne visine) i mala dugmad sa simbolima i vremenom
/// plejliste pri dnu. Prozor se crta uvećan celim brojem, kao glavni, pa je raspored isti pri svakom uvećanju.
/// </summary>
public static class PlaylistWindowLayout
{
    public const int RowHeight = 11;
    public const int QueueRows = 4;
    public const int TitleBarHeight = 14;
    public const int TabHeight = 14;
    public const int ScrollBarWidth = 8;
    public const int FrameThickness = 1;
    public const int MinimumWidth = 275;
    public const int DefaultWidth = 275;
    public const int DefaultHeight = 232;

    private const int Margin = 5;
    private const int Gap = 3;
    private const int ButtonGap = 2;
    private const int TabsTop = 16;
    private const int QueueHeaderHeight = 11;
    private const int ButtonHeight = 14;
    private const int ButtonWidth = 18;
    private const int BottomMargin = 4;
    private const int ClearQueueButtonWidth = 14;
    private const int CloseButtonSize = 9;
    private const int CloseButtonRightMargin = 2;
    private const int CloseButtonTop = 3;
    private const int MinimumListRows = 3;
    private const int SummaryGap = 4;
    private const int TabsToListGap = 2;

    /// <summary>Polje filtera ispod kartica: jedan red teksta sa okvirom.</summary>
    public const int FilterHeight = RowHeight + (2 * FrameThickness);

    private const int QueueHeight = (QueueRows * RowHeight) + (2 * FrameThickness);
    private const int QueueBlockHeight = QueueHeaderHeight + QueueHeight + Gap;
    private const int FilterTop = TabsTop + TabHeight + TabsToListGap;
    private const int ListTop = FilterTop + FilterHeight + TabsToListGap;

    public static Size DefaultSize => new(DefaultWidth, DefaultHeight);

    /// <summary>Najmanja visina: kartice, tri reda liste, (queue) i dugmad.</summary>
    public static int GetMinimumHeight(bool showQueue) =>
        ListTop + (MinimumListRows * RowHeight) + (2 * FrameThickness) + Gap + (showQueue ? QueueBlockHeight : 0) + ButtonHeight + BottomMargin;

    public static Size GetMinimumSize(bool showQueue) => new(MinimumWidth, GetMinimumHeight(showQueue));

    /// <summary>Raspored za prozor zadate veličine (manja od najmanje se podiže na nju). Bez queue-a lista ide do dugmadi.</summary>
    public static PlaylistWindowAreas Compute(Size size, bool showQueue)
    {
        var width = Math.Max(size.Width, MinimumWidth);
        var height = Math.Max(size.Height, GetMinimumHeight(showQueue));
        var inner = width - (2 * Margin);

        var buttonsTop = height - BottomMargin - ButtonHeight;
        var queue = Rectangle.Empty;
        var queueHeader = Rectangle.Empty;
        var clearQueue = Rectangle.Empty;
        var listBottom = buttonsTop - Gap;
        if (showQueue)
        {
            queue = new Rectangle(Margin, buttonsTop - Gap - QueueHeight, inner, QueueHeight);
            queueHeader = new Rectangle(Margin, queue.Top - QueueHeaderHeight, inner, QueueHeaderHeight);
            clearQueue = new Rectangle(queueHeader.Right - ClearQueueButtonWidth, queueHeader.Top, ClearQueueButtonWidth, QueueHeaderHeight);
            listBottom = queueHeader.Top - Gap;
        }

        var add = new Rectangle(Margin, buttonsTop, ButtonWidth, ButtonHeight);
        var remove = new Rectangle(add.Right + ButtonGap, buttonsTop, ButtonWidth, ButtonHeight);
        var enqueue = new Rectangle(remove.Right + ButtonGap, buttonsTop, ButtonWidth, ButtonHeight);
        var listMenu = new Rectangle(enqueue.Right + ButtonGap, buttonsTop, ButtonWidth, ButtonHeight);
        var summaryLeft = listMenu.Right + SummaryGap;

        return new PlaylistWindowAreas
        {
            TitleBar = new Rectangle(0, 0, width, TitleBarHeight),
            CloseButton = new Rectangle(width - CloseButtonRightMargin - CloseButtonSize, CloseButtonTop, CloseButtonSize, CloseButtonSize),
            Tabs = new Rectangle(Margin, TabsTop, inner, TabHeight),
            Filter = new Rectangle(Margin, FilterTop, inner - ButtonWidth - ButtonGap, FilterHeight),
            SortButton = new Rectangle(Margin + inner - ButtonWidth, FilterTop, ButtonWidth, FilterHeight),
            List = new Rectangle(Margin, ListTop, inner, listBottom - ListTop),
            QueueHeader = queueHeader,
            ClearQueueButton = clearQueue,
            Queue = queue,
            AddButton = add,
            RemoveButton = remove,
            EnqueueButton = enqueue,
            ListMenuButton = listMenu,
            Summary = new Rectangle(summaryLeft, buttonsTop, Math.Max(0, width - Margin - summaryLeft), ButtonHeight),
        };
    }

    /// <summary>Deo prozora na tački (u pikselima skina); lista i kartice su kontrole i ovde se ne računaju.</summary>
    public static PlaylistWindowPart HitTest(PlaylistWindowAreas areas, Point point)
    {
        ArgumentNullException.ThrowIfNull(areas);

        // Redosled je važan: dugme zatvaranja je iznad naslovne trake.
        (Rectangle Bounds, PlaylistWindowPart Part)[] hitAreas =
        [
            (areas.CloseButton, PlaylistWindowPart.CloseButton),
            (areas.TitleBar, PlaylistWindowPart.TitleBar),
            (areas.AddButton, PlaylistWindowPart.AddButton),
            (areas.RemoveButton, PlaylistWindowPart.RemoveButton),
            (areas.EnqueueButton, PlaylistWindowPart.EnqueueButton),
            (areas.ListMenuButton, PlaylistWindowPart.ListMenuButton),
            (areas.ClearQueueButton, PlaylistWindowPart.ClearQueueButton),
            (areas.SortButton, PlaylistWindowPart.SortButton),
        ];

        foreach (var (bounds, part) in hitAreas)
        {
            if (bounds.Contains(point))
            {
                return part;
            }
        }

        return PlaylistWindowPart.None;
    }
}
