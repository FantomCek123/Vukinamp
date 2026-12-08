using System.Drawing;

namespace VukinamP.UI.MainWindow;

/// <summary>
/// Raspored glavnog prozora u pikselima skina: klasičan Winamp prozor od 275×116, sa istim mestima dugmadi,
/// slajdera i LCD-a. Prozor se crta uvećan celim brojem (<c>zoom</c>), a raspored ostaje isti. Zato i klasični
/// Winamp skinovi (<c>.wsz</c>), kad dođu, mogu da se crtaju po istim koordinatama.
/// </summary>
public static class MainWindowLayout
{
    public static Size Size { get; } = new(275, 116);

    public static Rectangle TitleBar { get; } = new(0, 0, 275, 14);

    public static Rectangle MenuButton { get; } = new(6, 3, 9, 9);

    /// <summary>Odmah pored dugmeta za zatvaranje.</summary>
    public static Rectangle MinimizeButton { get; } = new(254, 3, 9, 9);

    public static Rectangle CloseButton { get; } = new(264, 3, 9, 9);

    /// <summary>Levi deo displeja: stanje, vreme i vizuelizacija.</summary>
    public static Rectangle Display { get; } = new(10, 22, 94, 38);

    /// <summary>
    /// Displej vizuelizacije ispod vremena (spektar ili osciloskop), na istom mestu i iste veličine kao u Winampu
    /// (76×16); klik menja režim.
    /// </summary>
    public static Rectangle Visualization { get; } = new(24, 43, 76, 16);

    /// <summary>Znak stanja: svira, pauza, stoji.</summary>
    public static Rectangle StatusIndicator { get; } = new(24, 28, 9, 9);

    /// <summary>Ceo prostor vremena (minus, četiri cifre i dvotačka), za klik.</summary>
    public static Rectangle Time { get; } = new(36, 26, 63, 13);

    /// <summary>Znak minus za preostalo vreme.</summary>
    public static Rectangle TimeMinus { get; } = new(36, 26, 9, 13);

    /// <summary>Četiri cifre vremena (MM:SS ili HH:MM), sleva nadesno.</summary>
    public static IReadOnlyList<Rectangle> TimeDigits { get; } =
    [
        new(48, 26, 9, 13),
        new(60, 26, 9, 13),
        new(78, 26, 9, 13),
        new(90, 26, 9, 13),
    ];

    public static Rectangle TimeColon { get; } = new(69, 26, 9, 13);

    /// <summary>Okvir naziva pesme.</summary>
    /// <remarks>Viši od klasičnog (12), da u normalnoj veličini stane krupniji natpis.</remarks>
    public static Rectangle TitleDisplay { get; } = new(109, 19, 158, 17);

    /// <summary>Tekst naziva pesme (pokretni natpis) unutar okvira.</summary>
    public static Rectangle TitleText { get; } = new(111, 20, 154, 15);

    /// <summary>
    /// Displej tranzicije ispod naziva pesme (u Winampu mesto za kbps, kHz i mono/stereo): težine plejlisti i sat
    /// tranzicije; klik otvara prozor "Transition properties".
    /// </summary>
    public static Rectangle Transition { get; } = new(109, 39, 158, 13);

    public static Rectangle Volume { get; } = new(107, 57, 68, 13);

    public static Size VolumeThumb { get; } = new(14, 11);

    public static Rectangle Balance { get; } = new(177, 57, 38, 13);

    public static Size BalanceThumb { get; } = new(14, 11);

    public static Rectangle PositionBar { get; } = new(16, 72, 248, 10);

    public static Size PositionThumb { get; } = new(29, 10);

    public static Rectangle Previous { get; } = new(16, 88, 23, 18);

    public static Rectangle Play { get; } = new(39, 88, 23, 18);

    public static Rectangle Pause { get; } = new(62, 88, 23, 18);

    public static Rectangle Stop { get; } = new(85, 88, 23, 18);

    public static Rectangle Next { get; } = new(108, 88, 22, 18);

    public static Rectangle Eject { get; } = new(136, 89, 22, 16);

    public static Rectangle Shuffle { get; } = new(164, 89, 46, 15);

    public static Rectangle Repeat { get; } = new(210, 89, 28, 15);

    /// <summary>
    /// Lampica Mute (sijalica i zvučnik) na mestu Winamp dugmeta "EQ": samo pokazuje stanje, nije dugme (odluka
    /// korisnika posle koraka 31b); Mute se menja tasterom M i iz menija. Klik na nju pomera prozor, kao pozadina.
    /// </summary>
    public static Rectangle Mute { get; } = new(219, 58, 23, 12);

    /// <summary>"PL": otvara i zatvara prozor plejliste (na mestu gde je u Winampu).</summary>
    public static Rectangle PlaylistToggle { get; } = new(242, 58, 23, 12);

    // Redosled je važan: dugmad naslovne trake su iznad same trake.
    private static readonly (Rectangle Bounds, MainWindowPart Part)[] HitAreas =
    [
        (MenuButton, MainWindowPart.MenuButton),
        (MinimizeButton, MainWindowPart.MinimizeButton),
        (CloseButton, MainWindowPart.CloseButton),
        (TitleBar, MainWindowPart.TitleBar),
        (Time, MainWindowPart.Time),
        (Visualization, MainWindowPart.Visualization),
        (Transition, MainWindowPart.Transition),
        (Volume, MainWindowPart.Volume),
        (Balance, MainWindowPart.Balance),
        (PositionBar, MainWindowPart.PositionBar),
        (Previous, MainWindowPart.Previous),
        (Play, MainWindowPart.Play),
        (Pause, MainWindowPart.Pause),
        (Stop, MainWindowPart.Stop),
        (Next, MainWindowPart.Next),
        (Eject, MainWindowPart.Eject),
        (Shuffle, MainWindowPart.Shuffle),
        (Repeat, MainWindowPart.Repeat),
        (PlaylistToggle, MainWindowPart.Playlist),
    ];

    /// <summary>Deo prozora na tački (u pikselima skina); <see cref="MainWindowPart.None"/> je pozadina.</summary>
    public static MainWindowPart HitTest(Point point)
    {
        foreach (var (bounds, part) in HitAreas)
        {
            if (bounds.Contains(point))
            {
                return part;
            }
        }

        return MainWindowPart.None;
    }

    /// <summary>Granice dela prozora; za pozadinu ceo prozor.</summary>
    public static Rectangle GetBounds(MainWindowPart part)
    {
        foreach (var (bounds, candidate) in HitAreas)
        {
            if (candidate == part)
            {
                return bounds;
            }
        }

        return new Rectangle(Point.Empty, Size);
    }
}
