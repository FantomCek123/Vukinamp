using VukinamP.UI.MainWindow;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Raspored trake sa komandama na dnu celog ekrana, u pikselima skina (crta se uvećana, kao prozori): gore traka
/// pozicije preko cele širine, ispod dugmad Prev, Play/Pause, Stop, Next, vreme, naziv pesme, glasnoća i dugme za
/// povratak u prozor. Klizači su iste veličine kao u glavnom prozoru.
/// </summary>
public static class VideoControlBarLayout
{
    public const int Height = 40;

    /// <summary>Najuža traka (uzan monitor ili veliko uvećanje): naziv pesme tada nestaje.</summary>
    public const int MinimumWidth = 260;

    private const int Margin = 6;
    private const int PositionTop = 4;
    private const int PositionHeight = 10;
    private const int RowTop = 19;
    private const int ButtonWidth = 23;
    private const int ButtonHeight = 18;
    private const int ButtonGap = 1;
    private const int TimeWidth = 70;
    private const int VolumeWidth = 68;
    private const int VolumeHeight = 13;
    private const int WindowButtonWidth = 18;
    private const int WindowButtonHeight = 14;
    private const int Gap = 6;

    public static Size PositionThumb => MainWindowLayout.PositionThumb;

    public static Size VolumeThumb => MainWindowLayout.VolumeThumb;

    /// <summary>Raspored za traku širine <paramref name="width"/> (pikseli skina), sa vrhom na nuli.</summary>
    public static VideoControlBarAreas Compute(int width)
    {
        width = Math.Max(width, MinimumWidth);

        var previous = new Rectangle(Margin, RowTop, ButtonWidth, ButtonHeight);
        var playPause = new Rectangle(previous.Right + ButtonGap, RowTop, ButtonWidth, ButtonHeight);
        var stop = new Rectangle(playPause.Right + ButtonGap, RowTop, ButtonWidth, ButtonHeight);
        var next = new Rectangle(stop.Right + ButtonGap, RowTop, ButtonWidth, ButtonHeight);
        var time = new Rectangle(next.Right + Gap, RowTop, TimeWidth, ButtonHeight);

        var window = new Rectangle(width - Margin - WindowButtonWidth, RowTop + ((ButtonHeight - WindowButtonHeight) / 2), WindowButtonWidth, WindowButtonHeight);
        var volume = new Rectangle(window.Left - Gap - VolumeWidth, RowTop + ((ButtonHeight - VolumeHeight) / 2), VolumeWidth, VolumeHeight);
        var titleLeft = time.Right + Gap;

        return new VideoControlBarAreas
        {
            Bar = new Rectangle(0, 0, width, Height),
            PositionBar = new Rectangle(Margin, PositionTop, width - (2 * Margin), PositionHeight),
            Previous = previous,
            PlayPause = playPause,
            Stop = stop,
            Next = next,
            Time = time,
            Title = new Rectangle(titleLeft, RowTop, Math.Max(0, volume.Left - Gap - titleLeft), ButtonHeight),
            Volume = volume,
            WindowButton = window,
        };
    }

    /// <summary>Deo trake na tački (pikseli skina, vrh trake na nuli); van trake <see cref="VideoControlPart.None"/>.</summary>
    public static VideoControlPart HitTest(VideoControlBarAreas areas, Point point)
    {
        ArgumentNullException.ThrowIfNull(areas);

        if (!areas.Bar.Contains(point))
        {
            return VideoControlPart.None;
        }

        (Rectangle Bounds, VideoControlPart Part)[] hitAreas =
        [
            (areas.PositionBar, VideoControlPart.PositionBar),
            (areas.Previous, VideoControlPart.Previous),
            (areas.PlayPause, VideoControlPart.PlayPause),
            (areas.Stop, VideoControlPart.Stop),
            (areas.Next, VideoControlPart.Next),
            (areas.Volume, VideoControlPart.Volume),
            (areas.WindowButton, VideoControlPart.WindowButton),
        ];

        foreach (var (bounds, part) in hitAreas)
        {
            if (bounds.Contains(point))
            {
                return part;
            }
        }

        return VideoControlPart.Bar;
    }
}
