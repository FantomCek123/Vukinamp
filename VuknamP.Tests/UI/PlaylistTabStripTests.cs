using System.Drawing;
using VuknamP.UI.PlaylistWindow;
using VuknamP.UI.Skins;

namespace VuknamP.Tests.UI;

public sealed class PlaylistTabStripTests
{
    private const int Width = 265;
    private const int Height = 14;

    private static readonly Color LedOn = Color.FromArgb(0x3C, 0xFF, 0x6A);
    private static readonly Color LedOff = Color.FromArgb(0x1C, 0x3A, 0x24);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TransitionToggle_LightIsOnOnlyWhileTransitionRuns(bool isOn)
    {
        using var skin = new DefaultSkin();
        using var strip = new PlaylistTabStrip(skin) { Size = new Size(Width, Height), IsTransitionOn = isOn };
        using var bitmap = new Bitmap(Width, Height);

        strip.DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height));

        // Sredina lampice u kockici skroz desno.
        var toggle = TabStripLayout.GetTransitionToggle(Width, Height);
        var center = bitmap.GetPixel(toggle.X + (toggle.Width / 2), toggle.Y + (toggle.Height / 2));
        Assert.Equal((isOn ? LedOn : LedOff).ToArgb(), center.ToArgb());
    }
}
