namespace VuknamP.UI.VideoWindow;

/// <summary>
/// Raspored prozora "Video" u pikselima skina, kao prozor plejliste: naslovna traka sa dugmetom za zatvaranje, slika
/// (rastegljiva) i uska donja traka sa dugmadima Fullscreen, 1×, 2× i menijem i opisom snimka. Prozor se crta uvećan
/// celim brojem kao ostali prozori; na celom ekranu okvira nema i slika zauzima sve.
/// </summary>
public static class VideoWindowLayout
{
    public const int TitleBarHeight = 14;
    public const int BottomBarHeight = 14;

    /// <summary>Visina okvira (naslovna i donja traka) koju slika nema.</summary>
    public const int ChromeHeight = TitleBarHeight + BottomBarHeight;

    /// <summary>Najmanji prozor: dugmad donje trake i bar malo slike.</summary>
    public static Size MinimumSize { get; } = new(120, ChromeHeight + 40);

    private const int Margin = 3;
    private const int ButtonWidth = 18;
    private const int ButtonHeight = 11;
    private const int ButtonGap = 2;
    private const int InfoGap = 4;
    private const int CloseButtonSize = 9;
    private const int CloseButtonRightMargin = 2;
    private const int CloseButtonTop = 3;
    private const int TitleButtonGap = 1;

    public static VideoWindowAreas Compute(Size size)
    {
        var width = Math.Max(size.Width, MinimumSize.Width);
        var height = Math.Max(size.Height, MinimumSize.Height);

        var bottomTop = height - BottomBarHeight;
        var buttonTop = bottomTop + ((BottomBarHeight - ButtonHeight) / 2);
        var fullscreen = new Rectangle(Margin, buttonTop, ButtonWidth, ButtonHeight);
        var normal = new Rectangle(fullscreen.Right + ButtonGap, buttonTop, ButtonWidth, ButtonHeight);
        var doubled = new Rectangle(normal.Right + ButtonGap, buttonTop, ButtonWidth, ButtonHeight);
        var menu = new Rectangle(doubled.Right + ButtonGap, buttonTop, ButtonWidth, ButtonHeight);
        var infoLeft = menu.Right + InfoGap;
        var close = new Rectangle(width - CloseButtonRightMargin - CloseButtonSize, CloseButtonTop, CloseButtonSize, CloseButtonSize);

        return new VideoWindowAreas
        {
            TitleBar = new Rectangle(0, 0, width, TitleBarHeight),
            CloseButton = close,
            MinimizeButton = new Rectangle(close.Left - TitleButtonGap - CloseButtonSize, CloseButtonTop, CloseButtonSize, CloseButtonSize),
            Video = new Rectangle(0, TitleBarHeight, width, bottomTop - TitleBarHeight),
            BottomBar = new Rectangle(0, bottomTop, width, BottomBarHeight),
            FullscreenButton = fullscreen,
            NormalSizeButton = normal,
            DoubleSizeButton = doubled,
            MenuButton = menu,
            Info = new Rectangle(infoLeft, bottomTop, Math.Max(0, width - Margin - infoLeft), BottomBarHeight),
        };
    }

    /// <summary>Deo prozora na tački (pikseli skina). Dugme zatvaranja je iznad naslovne trake.</summary>
    public static VideoWindowPart HitTest(VideoWindowAreas areas, Point point)
    {
        ArgumentNullException.ThrowIfNull(areas);

        (Rectangle Bounds, VideoWindowPart Part)[] hitAreas =
        [
            (areas.CloseButton, VideoWindowPart.CloseButton),
            (areas.MinimizeButton, VideoWindowPart.MinimizeButton),
            (areas.TitleBar, VideoWindowPart.TitleBar),
            (areas.FullscreenButton, VideoWindowPart.FullscreenButton),
            (areas.NormalSizeButton, VideoWindowPart.NormalSizeButton),
            (areas.DoubleSizeButton, VideoWindowPart.DoubleSizeButton),
            (areas.MenuButton, VideoWindowPart.MenuButton),
            (areas.Info, VideoWindowPart.Info),
            (areas.Video, VideoWindowPart.Video),
        ];

        foreach (var (bounds, part) in hitAreas)
        {
            if (bounds.Contains(point))
            {
                return part;
            }
        }

        return VideoWindowPart.None;
    }
}
