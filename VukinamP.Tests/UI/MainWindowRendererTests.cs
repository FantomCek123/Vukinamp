using System.Drawing;
using System.Drawing.Drawing2D;
using VukinamP.Playback.Player;
using VukinamP.UI.MainWindow;
using VukinamP.UI.Skins;

namespace VukinamP.Tests.UI;

/// <summary>Crtanje glavnog prozora ugrađenim skinom u sliku: svi delovi i stanja se crtaju bez greške, na pravim mestima.</summary>
public sealed class MainWindowRendererTests : IDisposable
{
    private readonly DefaultSkin _skin = new();

    public void Dispose() => _skin.Dispose();

    public static TheoryData<int> Zooms => [1, 2, 3];

    [Theory]
    [MemberData(nameof(Zooms))]
    public void Draw_EveryPartAndState_DoesNotThrow(int zoom)
    {
        var states = new[]
        {
            new MainWindowState(),
            new MainWindowState
            {
                Status = PlayerStatus.Playing,
                Time = new LcdTimeText(false, "0123", false),
                Title = "Đorđe Balašević - Ćaletova pesma (4:05)",
                PositionFraction = 0.3,
                Shuffle = true,
                PressedPart = MainWindowPart.Play,
            },
            new MainWindowState
            {
                Status = PlayerStatus.Paused,
                Time = new LcdTimeText(true, "9959", false),
                Title = new string('x', 200),
                TitleOffset = 75,
                VolumeFraction = 0,
                BalanceFraction = 0,
                Repeat = true,
                IsActive = false,
                PressedPart = MainWindowPart.Volume,
            },
            new MainWindowState { Status = PlayerStatus.Loading, BalanceFraction = 1, PositionFraction = 1, PressedPart = MainWindowPart.PositionBar },
        };

        foreach (var state in states)
        {
            using var image = Render(state, zoom);
            Assert.Equal(MainWindowLayout.Size.Width * zoom, image.Width);
        }
    }

    [Fact]
    public void Draw_TimeShown_LightsLcdSegments_BlankShowsOnlyGhost()
    {
        // Segment "a" (gore) prve cifre: upaljen za 8, ugašen kad je LCD prazan.
        var segment = new Point(MainWindowLayout.TimeDigits[0].X + 3, MainWindowLayout.TimeDigits[0].Y);

        using var lit = Render(new MainWindowState { Status = PlayerStatus.Playing, Time = new LcdTimeText(false, "8888", false) }, zoom: 1);
        using var blank = Render(new MainWindowState(), zoom: 1);

        Assert.True(lit.GetPixel(segment.X, segment.Y).G > 200, "Upaljen segment je jarko zelen.");
        Assert.True(blank.GetPixel(segment.X, segment.Y).G < 80, "Prazan LCD ima samo slabo vidljive segmente.");
    }

    [Fact]
    public void Draw_ScaledTitle_IsTallerAndStaysInsideTheDisplay()
    {
        var title = new MainWindowState { Title = "Hgjpqy ŠĐČ" };
        using var normal = Render(title, zoom: 1);
        using var large = Render(title with { TitleScale = 1.4f }, zoom: 1);

        var normalRows = GetLitTitleRows(normal);
        var largeRows = GetLitTitleRows(large);

        Assert.True(largeRows.Bottom - largeRows.Top > normalRows.Bottom - normalRows.Top, "Uvećan natpis je viši.");
        Assert.True(largeRows.Top >= MainWindowLayout.TitleText.Top && largeRows.Bottom <= MainWindowLayout.TitleText.Bottom);
    }

    [Fact]
    public void Draw_NegativeTime_ShowsMinus()
    {
        var minus = new Point(MainWindowLayout.TimeMinus.X + 3, MainWindowLayout.TimeMinus.Y + 5);

        using var negative = Render(new MainWindowState { Status = PlayerStatus.Playing, Time = new LcdTimeText(true, "0100", false) }, zoom: 1);
        using var positive = Render(new MainWindowState { Status = PlayerStatus.Playing, Time = new LcdTimeText(false, "0100", false) }, zoom: 1);

        Assert.True(negative.GetPixel(minus.X, minus.Y).G > 200);
        Assert.True(positive.GetPixel(minus.X, minus.Y).G < 80);
    }

    [Fact]
    public void Draw_PositionBarWithoutThumb_WhenSeekingIsNotPossible()
    {
        var thumbCenter = new Point(MainWindowLayout.PositionBar.X + 14, MainWindowLayout.PositionBar.Y + 1);

        using var withThumb = Render(new MainWindowState { PositionFraction = 0 }, zoom: 1);
        using var withoutThumb = Render(new MainWindowState { PositionFraction = null }, zoom: 1);

        Assert.NotEqual(withThumb.GetPixel(thumbCenter.X, thumbCenter.Y), withoutThumb.GetPixel(thumbCenter.X, thumbCenter.Y));
    }

    [Fact]
    public void Draw_TransitionDisplay_ShowsWeightsAndClock_PausedIsDimmer()
    {
        var area = MainWindowLayout.Transition;
        var left = Rectangle.FromLTRB(area.Left, area.Top, area.Left + (area.Width / 2), area.Bottom);
        var right = Rectangle.FromLTRB(area.Right - 40, area.Top, area.Right, area.Bottom);

        using var empty = Render(new MainWindowState(), zoom: 1);
        using var shown = Render(new MainWindowState { TransitionWeights = "Rock 60% / Jazz 40%", TransitionClock = "23/60 min" }, zoom: 1);
        using var paused = Render(
            new MainWindowState { TransitionWeights = "Rock 60% / Jazz 40%", TransitionClock = "23/60 min", TransitionPaused = true },
            zoom: 1);

        Assert.True(BrightestGreen(empty, area) < 120, "Prazan displej nema teksta.");
        Assert.True(BrightestGreen(shown, left) > 150, "Težine se vide levo.");
        Assert.True(BrightestGreen(shown, right) > 150, "Sat se vidi desno.");
        Assert.True(BrightestGreen(paused, area) < BrightestGreen(shown, area), "Pauzirana tranzicija je prigušena.");
    }

    [Fact]
    public void Draw_TransitionDisplay_PressedAndLongText_DoesNotThrow()
    {
        using var image = Render(
            new MainWindowState { TransitionWeights = new string('x', 300), TransitionClock = "1:05/2:00 h", PressedPart = MainWindowPart.Transition },
            zoom: 2);

        Assert.Equal(MainWindowLayout.Size.Width * 2, image.Width);
    }

    [Fact]
    public void DefaultSkin_UnknownTimeGlyph_Throws()
    {
        using var image = new Bitmap(20, 20);
        using var graphics = Graphics.FromImage(image);

        Assert.Throws<ArgumentOutOfRangeException>(() => _skin.DrawTimeGlyph(graphics, 'x', new Rectangle(0, 0, 9, 13)));
    }

    [Fact]
    public void DefaultSkin_MeasureTitle_GrowsWithText()
    {
        using var image = new Bitmap(1, 1);
        using var graphics = Graphics.FromImage(image);

        Assert.Equal(0, _skin.MeasureTitle(graphics, string.Empty));
        Assert.True(_skin.MeasureTitle(graphics, "Dugačak naziv pesme") > _skin.MeasureTitle(graphics, "Kratak"));
    }

    private static int BrightestGreen(Bitmap image, Rectangle area)
    {
        var brightest = 0;
        for (var y = area.Top; y < area.Bottom; y++)
        {
            for (var x = area.Left; x < area.Right; x++)
            {
                brightest = Math.Max(brightest, image.GetPixel(x, y).G);
            }
        }

        return brightest;
    }

    private Bitmap Render(MainWindowState state, int zoom)
    {
        var image = new Bitmap(MainWindowLayout.Size.Width * zoom, MainWindowLayout.Size.Height * zoom);
        using var graphics = Graphics.FromImage(image);
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.ScaleTransform(zoom, zoom);
        MainWindowRenderer.Draw(graphics, _skin, state);
        return image;
    }

    // Prvi i poslednji red (bez kraja) polja natpisa u kome ima zelenih slova.
    private static (int Top, int Bottom) GetLitTitleRows(Bitmap image)
    {
        var display = MainWindowLayout.TitleDisplay;
        int top = -1, bottom = -1;
        for (var y = display.Top; y < display.Bottom; y++)
        {
            for (var x = display.Left + 2; x < display.Right - 2; x++)
            {
                var pixel = image.GetPixel(x, y);
                if (pixel.G > 120 && pixel.G > pixel.B + 40)
                {
                    top = top < 0 ? y : top;
                    bottom = y + 1;
                    break;
                }
            }
        }

        return (top, bottom);
    }
}
