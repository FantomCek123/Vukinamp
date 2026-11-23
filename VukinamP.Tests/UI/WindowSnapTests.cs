using System.Drawing;
using VukinamP.UI.Windows;

namespace VukinamP.Tests.UI;

public sealed class WindowSnapTests
{
    private static readonly Rectangle Screen = new(0, 0, 1920, 1040);
    private static readonly Rectangle Main = new(500, 300, 550, 232);

    [Fact]
    public void Snap_NearBottomOfMain_DocksBelowAndAlignsLeft()
    {
        var moving = new Rectangle(506, 539, 550, 464);

        var snapped = WindowSnap.Snap(moving, [Main], Screen);

        Assert.Equal(new Point(500, 532), snapped.Location);
        Assert.Equal(DockSide.Below, WindowSnap.GetDockSide(Main, snapped));
    }

    [Fact]
    public void Snap_FarAway_DoesNotMove()
    {
        var moving = new Rectangle(1200, 700, 300, 200);

        Assert.Equal(moving, WindowSnap.Snap(moving, [Main], Screen));
    }

    [Fact]
    public void Snap_NearScreenEdge_SnapsInside()
    {
        var moving = new Rectangle(6, 1040 - 200 + 7, 300, 200);

        Assert.Equal(new Point(0, 840), WindowSnap.Snap(moving, [], Screen).Location);
    }

    [Fact]
    public void Snap_NearRightSideOfMain_DocksRight()
    {
        var moving = new Rectangle(Main.Right + 8, Main.Top - 4, 275, 232);

        var snapped = WindowSnap.Snap(moving, [Main], Screen);

        Assert.Equal(new Point(Main.Right, Main.Top), snapped.Location);
        Assert.Equal(DockSide.Right, WindowSnap.GetDockSide(Main, snapped));
    }

    [Fact]
    public void Snap_EdgeNearOnlyInOtherAxis_IsNotPulled()
    {
        // Prozor je daleko ispod glavnog: leva ivica je blizu, ali prozori nisu jedan uz drugog.
        var moving = new Rectangle(Main.Right + 5, Main.Bottom + 200, 275, 232);

        Assert.Equal(moving.Location, WindowSnap.Snap(moving, [Main], Screen).Location);
    }

    [Theory]
    [InlineData(500, 532, DockSide.Below)]
    [InlineData(700, 68, DockSide.Above)]
    [InlineData(1050, 350, DockSide.Right)]
    [InlineData(225, 300, DockSide.Left)]
    [InlineData(500, 533, DockSide.None)]
    [InlineData(1050, 532, DockSide.None)]
    public void GetDockSide_RequiresTouchingEdgesWithOverlap(int x, int y, DockSide expected)
    {
        var other = new Rectangle(x, y, 275, 232);

        Assert.Equal(expected, WindowSnap.GetDockSide(Main, other));
    }

    [Fact]
    public void Reattach_AfterShrink_StaysBelowAndLeftAligned()
    {
        var oldPlaylist = new Rectangle(Main.Left, Main.Bottom, 550, 464);
        var newMain = new Rectangle(Main.Left, Main.Top, 275, 116);

        var location = WindowSnap.Reattach(DockSide.Below, Main, oldPlaylist, newMain, new Size(275, 232));

        Assert.Equal(new Point(newMain.Left, newMain.Bottom), location);
    }

    [Fact]
    public void Reattach_AfterMove_KeepsOffsetAlongEdge()
    {
        var oldPlaylist = new Rectangle(Main.Left + 100, Main.Bottom, 275, 232);
        var newMain = Main with { X = Main.X + 40, Y = Main.Y - 30 };

        var location = WindowSnap.Reattach(DockSide.Below, Main, oldPlaylist, newMain, oldPlaylist.Size);

        Assert.Equal(new Point(newMain.Left + 100, newMain.Bottom), location);
    }

    [Fact]
    public void Reattach_AboveAndLeft_UseNewSize()
    {
        var newMain = new Rectangle(500, 300, 275, 116);

        Assert.Equal(new Point(500, 300 - 232), WindowSnap.Reattach(DockSide.Above, Main, new Rectangle(500, 68, 550, 232), newMain, new Size(275, 232)));
        Assert.Equal(new Point(500 - 275, 300), WindowSnap.Reattach(DockSide.Left, Main, new Rectangle(0, 300, 500, 232), newMain, new Size(275, 232)));
    }

    [Fact]
    public void Reattach_None_KeepsLocation()
    {
        var other = new Rectangle(10, 20, 30, 40);

        Assert.Equal(other.Location, WindowSnap.Reattach(DockSide.None, Main, other, Main, other.Size));
    }

    [Fact]
    public void Snap_WindowLyingOverMain_IsNotAlignedToItsEdges()
    {
        // Prozor preko glavnog (preklapaju se u obe ose): leva ivica blizu leve ivice glavnog ne privlači.
        var moving = new Rectangle(Main.Left + 6, Main.Top + 50, 275, 100);

        Assert.Equal(moving.Location, WindowSnap.Snap(moving, [Main], Screen).Location);
    }

    [Theory]
    [InlineData(500, 532, 0)]
    [InlineData(500, 540, 8)]
    [InlineData(1060, 300, 10)]
    [InlineData(600, 350, 0)]
    [InlineData(1070, 552, 20)]
    public void Gap_IsLargestDistanceBetweenEdges(int x, int y, int expected) =>
        Assert.Equal(expected, WindowSnap.Gap(Main, new Rectangle(x, y, 275, 232)));
}
