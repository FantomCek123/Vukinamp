using System.Drawing;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>
/// Raspored prozora plejliste u pikselima skina, u funkciji veličine prozora: naslovna traka, kartice plejlisti,
/// lista pesama (rastegljiva), red za puštanje (uvek vidljiv, stalne visine) i dugmad sa zbirnim redom pri dnu.
/// Prozor se crta uvećan celim brojem, kao glavni, pa je raspored isti pri svakom uvećanju.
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
    private const int TabsTop = 16;
    private const int QueueHeaderHeight = 11;
    private const int ButtonHeight = 14;
    private const int BottomMargin = 4;
    private const int AddButtonWidth = 38;
    private const int RemoveButtonWidth = 34;
    private const int EnqueueButtonWidth = 34;
    private const int ListMenuButtonWidth = 40;
    private const int ClearQueueButtonWidth = 44;
    private const int CloseButtonSize = 9;
    private const int CloseButtonRightMargin = 2;
    private const int CloseButtonTop = 3;
    private const int MinimumListRows = 3;
    private const int SummaryGap = 4;
    private const int TabsToListGap = 2;

    private const int QueueHeight = (QueueRows * RowHeight) + (2 * FrameThickness);
    private const int ListTop = TabsTop + TabHeight + TabsToListGap;

    public static int MinimumHeight =>
        ListTop + (MinimumListRows * RowHeight) + (2 * FrameThickness) + Gap + QueueHeaderHeight + QueueHeight + Gap + ButtonHeight + BottomMargin;

    public static Size MinimumSize => new(MinimumWidth, MinimumHeight);

    public static Size DefaultSize => new(DefaultWidth, DefaultHeight);

    /// <summary>Raspored za prozor zadate veličine (manja od <see cref="MinimumSize"/> se podiže na nju).</summary>
    public static PlaylistWindowAreas Compute(Size size)
    {
        var width = Math.Max(size.Width, MinimumWidth);
        var height = Math.Max(size.Height, MinimumHeight);
        var inner = width - (2 * Margin);

        var buttonsTop = height - BottomMargin - ButtonHeight;
        var queue = new Rectangle(Margin, buttonsTop - Gap - QueueHeight, inner, QueueHeight);
        var queueHeader = new Rectangle(Margin, queue.Top - QueueHeaderHeight, inner, QueueHeaderHeight);
        var listBottom = queueHeader.Top - Gap;

        var add = new Rectangle(Margin, buttonsTop, AddButtonWidth, ButtonHeight);
        var remove = new Rectangle(add.Right + Gap, buttonsTop, RemoveButtonWidth, ButtonHeight);
        var enqueue = new Rectangle(remove.Right + Gap, buttonsTop, EnqueueButtonWidth, ButtonHeight);
        var listMenu = new Rectangle(enqueue.Right + Gap, buttonsTop, ListMenuButtonWidth, ButtonHeight);
        var summaryLeft = listMenu.Right + SummaryGap;

        return new PlaylistWindowAreas
        {
            TitleBar = new Rectangle(0, 0, width, TitleBarHeight),
            CloseButton = new Rectangle(width - CloseButtonRightMargin - CloseButtonSize, CloseButtonTop, CloseButtonSize, CloseButtonSize),
            Tabs = new Rectangle(Margin, TabsTop, inner, TabHeight),
            List = new Rectangle(Margin, ListTop, inner, listBottom - ListTop),
            QueueHeader = queueHeader,
            ClearQueueButton = new Rectangle(queueHeader.Right - ClearQueueButtonWidth, queueHeader.Top, ClearQueueButtonWidth, QueueHeaderHeight),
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
