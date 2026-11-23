using VukinamP.UI.PlaylistWindow;

namespace VukinamP.Tests.UI;

public sealed class TabStripLayoutTests
{
    [Fact]
    public void GetTabWidth_IsClamped()
    {
        Assert.Equal(TabStripLayout.MinTabWidth, TabStripLayout.GetTabWidth(1));
        Assert.Equal(TabStripLayout.MaxTabWidth, TabStripLayout.GetTabWidth(1000));
        Assert.Equal(50 + TabStripLayout.TabPadding, TabStripLayout.GetTabWidth(49.2f));
    }

    [Fact]
    public void GetTabBounds_AreConsecutiveWithGap()
    {
        var bounds = TabStripLayout.GetTabBounds([30, 40, 50], 14);

        Assert.Equal(0, bounds[0].X);
        Assert.Equal(30 + TabStripLayout.TabGap, bounds[1].X);
        Assert.Equal(30 + 40 + (2 * TabStripLayout.TabGap), bounds[2].X);
        Assert.Equal(14, bounds[2].Height);
        Assert.Equal(30 + 40 + 50 + (2 * TabStripLayout.TabGap), TabStripLayout.GetTotalWidth([30, 40, 50]));
    }

    [Fact]
    public void TransitionToggle_IsAtRightEdge_AddButtonLeftOfIt_TabsAreaLeavesRoom()
    {
        var toggle = TabStripLayout.GetTransitionToggle(265, 14);
        var add = TabStripLayout.GetAddButton(265, 14);

        Assert.Equal(265, toggle.Right);
        Assert.Equal(TabStripLayout.TransitionToggleWidth, toggle.Width);
        Assert.Equal(toggle.Left - TabStripLayout.TabGap, add.Right);
        Assert.Equal(TabStripLayout.AddButtonWidth, add.Width);
        Assert.True(TabStripLayout.GetTabsAreaWidth(265) < add.Left);
        Assert.False(add.IntersectsWith(toggle));
    }

    [Fact]
    public void ScrollToTab_FitsWithoutScrolling_StaysAtZero() =>
        Assert.Equal(0, TabStripLayout.ScrollToTab([40, 40], 1, 200, 0));

    [Fact]
    public void ScrollToTab_LastTab_ScrollsSoItsRightEdgeIsVisible()
    {
        int[] widths = [80, 80, 80, 80];

        var offset = TabStripLayout.ScrollToTab(widths, 3, 200, 0);

        var last = TabStripLayout.GetTabBounds(widths, 0)[3];
        Assert.Equal(last.Right - 200, offset);
    }

    [Fact]
    public void ScrollToTab_FirstTab_ScrollsBackToStart() =>
        Assert.Equal(0, TabStripLayout.ScrollToTab([80, 80, 80, 80], 0, 200, 150));

    [Fact]
    public void ScrollToTab_AlreadyVisible_KeepsOffset() =>
        Assert.Equal(40, TabStripLayout.ScrollToTab([80, 80, 80, 80], 1, 200, 40));

    [Fact]
    public void ClampOffset_NeverNegativeNorPastEnd()
    {
        int[] widths = [80, 80, 80];

        Assert.Equal(0, TabStripLayout.ClampOffset(widths, 100, -5));
        Assert.Equal(TabStripLayout.GetTotalWidth(widths) - 100, TabStripLayout.ClampOffset(widths, 100, 1000));
        Assert.Equal(0, TabStripLayout.ClampOffset(widths, 1000, 50));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(79, 0)]
    [InlineData(80, -1)]
    [InlineData(81, 1)]
    [InlineData(160, 1)]
    [InlineData(500, -1)]
    [InlineData(-1, -1)]
    public void TabAt_FindsTab(int x, int expected) =>
        Assert.Equal(expected, TabStripLayout.TabAt([80, 80, 80], 1000, 0, x));

    [Theory]
    [InlineData(0, 5, 0)]
    [InlineData(0, 100, 0)]
    [InlineData(0, 130, 1)]
    [InlineData(0, 300, 2)]
    [InlineData(2, 5, 0)]
    [InlineData(2, 100, 1)]
    [InlineData(2, 230, 2)]
    [InlineData(1, 200, 1)]
    public void DropIndexAt_CountsOtherTabsLeftOfPoint(int dragIndex, int x, int expected) =>
        Assert.Equal(expected, TabStripLayout.DropIndexAt([80, 80, 80], 0, x, dragIndex));

    [Fact]
    public void GetDropMarkerX_IsAtBoundaryBetweenOtherTabs()
    {
        int[] widths = [80, 80, 80];

        Assert.Equal(0, TabStripLayout.GetDropMarkerX(widths, 0, 2, 0));
        Assert.Equal(80, TabStripLayout.GetDropMarkerX(widths, 0, 2, 1));
        Assert.Equal(161, TabStripLayout.GetDropMarkerX(widths, 0, 0, 1));
        Assert.Equal(161 - 30, TabStripLayout.GetDropMarkerX(widths, 30, 0, 1));
    }

    [Fact]
    public void TabAt_UsesOffset_AndIgnoresAddButtonArea()
    {
        int[] widths = [80, 80, 80];

        Assert.Equal(1, TabStripLayout.TabAt(widths, 100, 70, 15));
        Assert.Equal(-1, TabStripLayout.TabAt(widths, 100, 70, 100));
    }
}
