using System.Drawing;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Raspored prozora plejliste u pikselima skina, u funkciji veličine prozora: naslovna traka, kartice plejlisti,
/// polje filtera (korak 31b), lista pesama (rastegljiva), queue (samo kad je uključen, stalne visine) i mala dugmad sa simbolima i vremenom
/// plejliste pri dnu. Prozor se crta uvećan celim brojem, kao glavni, pa je raspored isti pri svakom uvećanju.
/// <para>
/// <c>textScale</c>: koliko su kartice, filter, lista i queue uvećani u odnosu na ostatak prozora. Bez Double size je 2,
/// pa su slova ista kao na Double size (zahtev korisnika), a ti delovi dvostruko viši; dugmad i naslovna traka ostaju.
/// </para>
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
    private const int HideQueueButtonWidth = 14;
    private const int CloseButtonSize = 9;
    private const int CloseButtonRightMargin = 2;
    private const int CloseButtonTop = 3;
    private const int MinimumListRows = 3;
    private const int SummaryGap = 4;
    private const int TabsToListGap = 2;

    /// <summary>Polje filtera ispod kartica: jedan red teksta sa okvirom.</summary>
    public const int FilterHeight = RowHeight + (2 * FrameThickness);

    private const int QueueHeight = (QueueRows * RowHeight) + (2 * FrameThickness);

    public static Size DefaultSize => new(DefaultWidth, DefaultHeight);

    /// <summary>Najmanja visina: kartice, tri reda liste, (queue) i dugmad.</summary>
    public static int GetMinimumHeight(bool showQueue, int textScale = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(textScale, 1);

        var queueBlock = showQueue ? ((QueueHeaderHeight + QueueHeight) * textScale) + Gap : 0;
        return GetListTop(textScale) + (((MinimumListRows * RowHeight) + (2 * FrameThickness)) * textScale) + Gap + queueBlock
            + ButtonHeight + BottomMargin;
    }

    public static Size GetMinimumSize(bool showQueue, int textScale = 1) => new(MinimumWidth, GetMinimumHeight(showQueue, textScale));

    /// <summary>Raspored za prozor zadate veličine (manja od najmanje se podiže na nju). Bez queue-a lista ide do dugmadi.</summary>
    public static PlaylistWindowAreas Compute(Size size, bool showQueue, int textScale = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(textScale, 1);

        var width = Math.Max(size.Width, MinimumWidth);
        var height = Math.Max(size.Height, GetMinimumHeight(showQueue, textScale));
        var inner = width - (2 * Margin);
        var tabHeight = TabHeight * textScale;
        var filterTop = TabsTop + tabHeight + TabsToListGap;
        var filterHeight = FilterHeight * textScale;
        var listTop = GetListTop(textScale);
        var queueHeight = QueueHeight * textScale;
        var queueHeaderHeight = QueueHeaderHeight * textScale;

        var buttonsTop = height - BottomMargin - ButtonHeight;
        var queue = Rectangle.Empty;
        var queueHeader = Rectangle.Empty;
        var clearQueue = Rectangle.Empty;
        var listBottom = buttonsTop - Gap;
        if (showQueue)
        {
            queue = new Rectangle(Margin, buttonsTop - Gap - queueHeight, inner, queueHeight);
            queueHeader = new Rectangle(Margin, queue.Top - queueHeaderHeight, inner, queueHeaderHeight);
            clearQueue = new Rectangle(queueHeader.Right - HideQueueButtonWidth, queueHeader.Top, HideQueueButtonWidth, queueHeaderHeight);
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
            Tabs = new Rectangle(Margin, TabsTop, inner, tabHeight),
            Filter = new Rectangle(Margin, filterTop, inner - ButtonWidth - ButtonGap, filterHeight),
            SortButton = new Rectangle(Margin + inner - ButtonWidth, filterTop, ButtonWidth, filterHeight),
            List = new Rectangle(Margin, listTop, inner, listBottom - listTop),
            QueueHeader = queueHeader,
            HideQueueButton = clearQueue,
            Queue = queue,
            AddButton = add,
            RemoveButton = remove,
            EnqueueButton = enqueue,
            ListMenuButton = listMenu,
            Summary = new Rectangle(summaryLeft, buttonsTop, Math.Max(0, width - Margin - summaryLeft), ButtonHeight),
        };
    }

    private static int GetListTop(int textScale) =>
        TabsTop + (TabHeight * textScale) + TabsToListGap + (FilterHeight * textScale) + TabsToListGap;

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
            (areas.HideQueueButton, PlaylistWindowPart.HideQueueButton),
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
