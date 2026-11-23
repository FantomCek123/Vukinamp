using System.Drawing;
using VukinamP.UI.SearchWindow;

namespace VukinamP.Tests.UI.SearchWindow;

public sealed class SearchSweepTests
{
    private const int RowsTop = 24;
    private static readonly Size ListSize = new(800, 400);

    [Theory]
    [InlineData(100, 200, false)]
    [InlineData(0, RowsTop, false)]
    [InlineData(799, 399, false)]
    [InlineData(-1, 200, true)]
    [InlineData(800, 200, true)]
    [InlineData(100, 400, true)]
    [InlineData(100, 10, true)]
    public void LeavesList_OutsideRows(int x, int y, bool expected) =>
        Assert.Equal(expected, SearchSweep.LeavesList(new Point(x, y), RowsTop, ListSize));

    [Theory]
    [InlineData(150, 300, false)]
    [InlineData(198, 300, false)]
    [InlineData(102, 120, false)]
    [InlineData(199, 300, true)]
    [InlineData(101, 300, true)]
    [InlineData(150, 401, true)]
    public void StartsDrag_SidewaysOrOutsideList(int x, int y, bool expected) =>
        Assert.Equal(expected, SearchSweep.StartsDrag(new Point(x, y), pressX: 150, sidewaysLimit: 48, RowsTop, ListSize));

    [Fact]
    public void Target_RowUnderMouse_LastRowBelowShortList_NoneInEmptyList()
    {
        Assert.Equal(7, SearchSweep.GetTargetIndex(hitIndex: 7, count: 100));
        Assert.Equal(4, SearchSweep.GetTargetIndex(hitIndex: -1, count: 5));
        Assert.Equal(-1, SearchSweep.GetTargetIndex(hitIndex: -1, count: 0));
    }

    [Fact]
    public void Range_WorksInBothDirections()
    {
        Assert.Equal((3, 8), SearchSweep.GetRange(3, 8));
        Assert.Equal((3, 8), SearchSweep.GetRange(8, 3));
        Assert.Equal((5, 5), SearchSweep.GetRange(5, 5));
    }
}
