using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using VukinamP.UI.PlaylistWindow;
using VukinamP.UI.Skins;

namespace VukinamP.Tests.UI;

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
        var center = Color.Empty;

        // Kontrola prima prevlačenje fajlova (OLE) i ima tooltip, pa se pravi na STA niti kao u aplikaciji;
        // na MTA niti iz pula pravljenje prozora je ponekad trajalo minutima.
        RunOnStaThread(() =>
        {
            using var skin = new DefaultSkin();
            using var strip = new PlaylistTabStrip(skin) { Size = new Size(Width, Height), IsTransitionOn = isOn };
            using var bitmap = new Bitmap(Width, Height);

            strip.DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height));

            // Sredina lampice u kockici skroz desno.
            var toggle = TabStripLayout.GetTransitionToggle(Width, Height);
            center = bitmap.GetPixel(toggle.X + (toggle.Width / 2), toggle.Y + (toggle.Height / 2));
        });

        Assert.Equal((isOn ? LedOn : LedOff).ToArgb(), center.ToArgb());
    }

    private static void RunOnStaThread(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);
                action();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
