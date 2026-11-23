using System.Drawing;
using System.Drawing.Drawing2D;
using VukinamP.UI.MainWindow;
using VukinamP.UI.PlaylistWindow;
using VukinamP.UI.Skins;

namespace VukinamP.Tests.UI;

/// <summary>Crtanje delova prozora plejliste ugrađenim skinom u sliku.</summary>
public sealed class PlaylistWindowRendererTests : IDisposable
{
    private readonly DefaultSkin _skin = new();

    public void Dispose() => _skin.Dispose();

    public static TheoryData<int> Zooms => [1, 2, 3];

    [Theory]
    [MemberData(nameof(Zooms))]
    public void DrawAllParts_DoesNotThrow(int zoom)
    {
        var size = PlaylistWindowLayout.DefaultSize;
        var areas = PlaylistWindowLayout.Compute(size, showQueue: true);
        using var image = new Bitmap(size.Width * zoom, size.Height * zoom);
        using var graphics = Graphics.FromImage(image);
        graphics.ScaleTransform(zoom, zoom);

        _skin.DrawWindowFrame(graphics, new Rectangle(Point.Empty, size));
        _skin.DrawWindowTitleBar(graphics, areas.TitleBar, "PLEJLISTA", isActive: true);
        _skin.DrawWindowTitleBar(graphics, areas.TitleBar, "PLEJLISTA", isActive: false);
        _skin.DrawButton(graphics, SkinButton.Close, areas.CloseButton, isPressed: false);
        _skin.DrawWindowBackground(graphics, areas.Tabs);
        foreach (var glyph in Enum.GetValues<SkinGlyph>())
        {
            _skin.DrawGlyphButton(graphics, areas.AddButton, glyph, isPressed: false);
            _skin.DrawGlyphButton(graphics, areas.AddButton, glyph, isPressed: true);
        }
        _skin.DrawTab(graphics, new Rectangle(5, 16, 60, 14), "1 Plejlista", isSelected: true);
        _skin.DrawTab(graphics, new Rectangle(66, 16, 60, 14), "2 Ćirilica đž", isSelected: false);
        _skin.DrawListFrame(graphics, areas.List);

        var track = new Rectangle(areas.List.Right - 9, areas.List.Y + 1, 8, 40);
        _skin.DrawScrollBar(graphics, track, new Rectangle(track.X, track.Y + 4, 8, 12), isPressed: false);
        _skin.DrawScrollBar(graphics, track, new Rectangle(track.X, track.Y + 4, 8, 12), isPressed: true);
        _skin.DrawScrollBar(graphics, track, null, isPressed: false);

        foreach (var alignment in Enum.GetValues<ListTextAlignment>())
        {
            _skin.DrawListText(graphics, "1. Đorđe Balašević - Ćaletova pesma, veoma dug naslov koji ne staje", areas.List, _skin.List.Text, alignment);
        }

        Assert.Equal(size.Width * zoom, image.Width);
    }

    [Fact]
    public void DrawGlyphButton_DrawsDifferentSymbols()
    {
        var bounds = new Rectangle(0, 0, 18, 14);
        var images = Enum.GetValues<SkinGlyph>().Select(glyph =>
        {
            using var image = new Bitmap(bounds.Width, bounds.Height);
            using var graphics = Graphics.FromImage(image);
            _skin.DrawGlyphButton(graphics, bounds, glyph, isPressed: false);
            return string.Concat(Enumerable.Range(0, bounds.Width * bounds.Height).Select(i => image.GetPixel(i % bounds.Width, i / bounds.Width).ToArgb().ToString("X8", System.Globalization.CultureInfo.InvariantCulture)));
        }).ToList();

        Assert.Equal(images.Count, images.Distinct().Count());
    }

    [Fact]
    public void DrawListFrame_FillsWithListBackground()
    {
        using var image = new Bitmap(40, 30);
        using var graphics = Graphics.FromImage(image);

        _skin.DrawListFrame(graphics, new Rectangle(0, 0, 40, 30));

        Assert.Equal(_skin.List.Background.ToArgb(), image.GetPixel(20, 15).ToArgb());
    }

    [Fact]
    public void DrawListText_TrimsLongText_AndStaysInsideBounds()
    {
        using var image = new Bitmap(60, 20);
        using var graphics = Graphics.FromImage(image);
        graphics.Clear(Color.Black);
        graphics.PixelOffsetMode = PixelOffsetMode.Half;

        _skin.DrawListText(graphics, new string('W', 100), new Rectangle(5, 0, 30, 20), Color.White, ListTextAlignment.Left);

        bool AnyLit(int from, int count) =>
            Enumerable.Range(from, count).SelectMany(x => Enumerable.Range(0, 20).Select(y => image.GetPixel(x, y))).Any(pixel => pixel.R > 0);

        Assert.False(AnyLit(36, 24));
        Assert.True(AnyLit(5, 30));
    }

    [Fact]
    public void MeasureListText_GrowsWithText()
    {
        using var image = new Bitmap(1, 1);
        using var graphics = Graphics.FromImage(image);

        Assert.Equal(0, _skin.MeasureListText(graphics, string.Empty));
        Assert.True(_skin.MeasureListText(graphics, "abcdefgh") > _skin.MeasureListText(graphics, "abc"));
    }

    [Fact]
    public void PlaylistToggle_IsDrawnInMainWindow_AndLitWhenVisible()
    {
        Bitmap Render(bool visible)
        {
            var image = new Bitmap(MainWindowLayout.Size.Width, MainWindowLayout.Size.Height);
            using var graphics = Graphics.FromImage(image);
            MainWindowRenderer.Draw(graphics, _skin, new MainWindowState { PlaylistVisible = visible });
            return image;
        }

        using var off = Render(false);
        using var on = Render(true);

        // Sijalica (LED) na levoj strani dugmeta.
        var toggle = MainWindowLayout.PlaylistToggle;
        var led = new Point(toggle.X + 4, toggle.Y + (toggle.Height / 2));
        Assert.NotEqual(off.GetPixel(led.X, led.Y).ToArgb(), on.GetPixel(led.X, led.Y).ToArgb());
    }

    [Fact]
    public void MuteToggle_IsDrawnInMainWindow_AndLitWhenMuted()
    {
        Bitmap Render(bool muted)
        {
            var image = new Bitmap(MainWindowLayout.Size.Width, MainWindowLayout.Size.Height);
            using var graphics = Graphics.FromImage(image);
            MainWindowRenderer.Draw(graphics, _skin, new MainWindowState { Muted = muted });
            return image;
        }

        using var off = Render(false);
        using var on = Render(true);

        var toggle = MainWindowLayout.Mute;
        var led = new Point(toggle.X + 4, toggle.Y + (toggle.Height / 2));
        Assert.NotEqual(off.GetPixel(led.X, led.Y).ToArgb(), on.GetPixel(led.X, led.Y).ToArgb());

        // Znak zvučnika je nacrtan desno od sijalice (ima svetlih piksela znaka).
        var hasLabel = false;
        for (var x = led.X + 4; x < toggle.Right - 1 && !hasLabel; x++)
        {
            for (var y = toggle.Top + 1; y < toggle.Bottom - 1 && !hasLabel; y++)
            {
                hasLabel = off.GetPixel(x, y).GetBrightness() > 0.5f;
            }
        }

        Assert.True(hasLabel);
    }
}
