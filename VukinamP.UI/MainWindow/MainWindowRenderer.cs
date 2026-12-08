using System.Drawing;
using System.Drawing.Text;
using VukinamP.UI.Skins;

namespace VukinamP.UI.MainWindow;

/// <summary>
/// Crta glavni prozor: za svaki deo rasporeda (<see cref="MainWindowLayout"/>) pozove skin sa stanjem iz
/// <see cref="MainWindowState"/>. Crta u pikselima skina; uvećanje zadaje pozivalac transformacijom.
/// </summary>
public static class MainWindowRenderer
{
    public static void Draw(Graphics graphics, ISkin skin, MainWindowState state)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(state);

        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        skin.DrawBackground(graphics, new Rectangle(Point.Empty, MainWindowLayout.Size));
        skin.DrawTitleBar(graphics, MainWindowLayout.TitleBar, state.IsActive);
        DrawButton(graphics, skin, state, SkinButton.Menu, MainWindowPart.MenuButton, MainWindowLayout.MenuButton);
        DrawButton(graphics, skin, state, SkinButton.Minimize, MainWindowPart.MinimizeButton, MainWindowLayout.MinimizeButton);
        DrawButton(graphics, skin, state, SkinButton.Close, MainWindowPart.CloseButton, MainWindowLayout.CloseButton);

        skin.DrawStatus(graphics, state.Status, MainWindowLayout.StatusIndicator);
        DrawTime(graphics, skin, state.Time);
        skin.DrawVisualization(graphics, MainWindowLayout.Visualization, state.Visualization);
        DrawTitle(graphics, skin, state.Title, state.TitleOffset, state.TitleScale);
        skin.DrawTransitionDisplay(
            graphics,
            MainWindowLayout.Transition,
            state.TransitionWeights,
            state.TransitionClock,
            state.TransitionPaused,
            state.PressedPart == MainWindowPart.Transition);

        skin.DrawSlider(
            graphics,
            SkinSlider.Volume,
            MainWindowLayout.Volume,
            SliderGeometry.GetThumb(MainWindowLayout.Volume, MainWindowLayout.VolumeThumb, state.VolumeFraction),
            state.VolumeFraction,
            state.PressedPart == MainWindowPart.Volume);
        skin.DrawSlider(
            graphics,
            SkinSlider.Balance,
            MainWindowLayout.Balance,
            SliderGeometry.GetThumb(MainWindowLayout.Balance, MainWindowLayout.BalanceThumb, state.BalanceFraction),
            state.BalanceFraction,
            state.PressedPart == MainWindowPart.Balance);
        skin.DrawPositionBar(
            graphics,
            MainWindowLayout.PositionBar,
            state.PositionFraction is { } position
                ? SliderGeometry.GetThumb(MainWindowLayout.PositionBar, MainWindowLayout.PositionThumb, position)
                : null,
            state.PressedPart == MainWindowPart.PositionBar);

        DrawButton(graphics, skin, state, SkinButton.Previous, MainWindowPart.Previous, MainWindowLayout.Previous);
        DrawButton(graphics, skin, state, SkinButton.Play, MainWindowPart.Play, MainWindowLayout.Play);
        DrawButton(graphics, skin, state, SkinButton.Pause, MainWindowPart.Pause, MainWindowLayout.Pause);
        DrawButton(graphics, skin, state, SkinButton.Stop, MainWindowPart.Stop, MainWindowLayout.Stop);
        DrawButton(graphics, skin, state, SkinButton.Next, MainWindowPart.Next, MainWindowLayout.Next);
        DrawButton(graphics, skin, state, SkinButton.Eject, MainWindowPart.Eject, MainWindowLayout.Eject);

        skin.DrawToggle(graphics, SkinToggle.Shuffle, MainWindowLayout.Shuffle, state.Shuffle, state.PressedPart == MainWindowPart.Shuffle);
        skin.DrawToggle(graphics, SkinToggle.Repeat, MainWindowLayout.Repeat, state.Repeat, state.PressedPart == MainWindowPart.Repeat);
        skin.DrawMuteIndicator(graphics, MainWindowLayout.Mute, state.Muted);
        skin.DrawToggle(
            graphics,
            SkinToggle.Playlist,
            MainWindowLayout.PlaylistToggle,
            state.PlaylistVisible,
            state.PressedPart == MainWindowPart.Playlist);
    }

    private static void DrawButton(Graphics graphics, ISkin skin, MainWindowState state, SkinButton button, MainWindowPart part, Rectangle bounds) =>
        skin.DrawButton(graphics, button, bounds, state.PressedPart == part);

    private static void DrawTime(Graphics graphics, ISkin skin, LcdTimeText? time)
    {
        var digits = MainWindowLayout.TimeDigits;

        if (time is not { } shown)
        {
            for (var i = 0; i < digits.Count; i++)
            {
                skin.DrawTimeGlyph(graphics, ' ', digits[i]);
            }

            return;
        }

        if (shown.IsNegative)
        {
            skin.DrawTimeGlyph(graphics, '-', MainWindowLayout.TimeMinus);
        }

        for (var i = 0; i < digits.Count; i++)
        {
            skin.DrawTimeGlyph(graphics, shown.Digits[i], digits[i]);
        }

        skin.DrawTimeGlyph(graphics, ':', MainWindowLayout.TimeColon);
    }

    // Pokretni natpis: tekst klizi ulevo, a ponovljeni tekst ide za njim, pa nema praznog prostora. Uvećan natpis se
    // crta uvećanjem platna oko sredine polja, pa su pomak i širina i dalje u pikselima skina.
    private static void DrawTitle(Graphics graphics, ISkin skin, string title, int offset, float scale)
    {
        if (title.Length == 0)
        {
            return;
        }

        var bounds = MainWindowLayout.TitleText;
        var state = graphics.Save();
        try
        {
            graphics.SetClip(bounds);
            graphics.TranslateTransform(bounds.X - offset, bounds.Y + (bounds.Height / 2f));
            graphics.ScaleTransform(scale, scale);

            // Red teksta centriran oko nule; visina je visina polja u uvećanim jedinicama.
            var halfHeight = (int)Math.Ceiling(bounds.Height / scale / 2);
            var line = new Rectangle(0, -halfHeight, bounds.Width, 2 * halfHeight);
            skin.DrawTitleText(graphics, title, line, 0);

            var width = skin.MeasureTitle(graphics, title) * scale;
            if (width > bounds.Width)
            {
                skin.DrawTitleText(graphics, title, line, Marquee.GetRepeatOffset(width) / scale);
            }
        }
        finally
        {
            graphics.Restore(state);
        }
    }
}
