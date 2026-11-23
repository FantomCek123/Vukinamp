using System.Drawing;
using VukinamP.UI.Windows;

namespace VukinamP.Tests.UI;

public sealed class WindowRestoreTests
{
    private static readonly Size MainSize = new(550, 232);

    // Glavni monitor 1920×1080 (traka zadataka dole) i drugi levo od njega.
    private static readonly Rectangle Primary = new(0, 0, 1920, 1040);
    private static readonly Rectangle Left = new(-1600, 100, 1600, 860);
    private static readonly Rectangle[] TwoMonitors = [Primary, Left];

    [Fact]
    public void VisibleOnPrimary_Unchanged()
    {
        Assert.Equal(new Point(300, 400), WindowRestore.Fit(new Point(300, 400), MainSize, TwoMonitors, Primary));
    }

    [Fact]
    public void VisibleOnSecondMonitor_Unchanged()
    {
        Assert.Equal(new Point(-1200, 300), WindowRestore.Fit(new Point(-1200, 300), MainSize, TwoMonitors, Primary));
    }

    [Fact]
    public void PartlyOffScreenButGrabbable_Unchanged()
    {
        // Snap na ivicu ili namerno izguran desno: naslov se i dalje vidi.
        Assert.Equal(new Point(1800, 500), WindowRestore.Fit(new Point(1800, 500), MainSize, TwoMonitors, Primary));
    }

    [Fact]
    public void MonitorUnplugged_MovedOntoNearestMonitor()
    {
        // Zapamćen na levom monitoru, koji više nije priključen.
        var fitted = WindowRestore.Fit(new Point(-1200, 300), MainSize, [Primary], Primary);

        Assert.Equal(new Point(0, 300), fitted);
    }

    [Fact]
    public void TitleAboveScreen_MovedDown()
    {
        var fitted = WindowRestore.Fit(new Point(300, -150), MainSize, TwoMonitors, Primary);

        Assert.Equal(new Point(300, 0), fitted);
    }

    [Fact]
    public void FarAway_MovedOntoNearestMonitor()
    {
        var fitted = WindowRestore.Fit(new Point(5000, 5000), MainSize, TwoMonitors, Primary);

        Assert.Equal(new Point(Primary.Right - MainSize.Width, Primary.Bottom - MainSize.Height), fitted);
    }

    [Fact]
    public void LargerThanScreen_AlignedToTopLeft()
    {
        var fitted = WindowRestore.Fit(new Point(9000, 9000), new Size(3000, 2000), [Primary], Primary);

        Assert.Equal(Primary.Location, fitted);
    }

    [Fact]
    public void NoScreens_UsesFallbackArea()
    {
        var fitted = WindowRestore.Fit(new Point(-5000, 0), MainSize, [], Primary);

        Assert.Equal(new Point(0, 0), fitted);
    }
}
