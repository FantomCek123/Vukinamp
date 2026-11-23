using System.Drawing;
using VukinamP.UI.PlaylistWindow;

namespace VukinamP.Tests.UI;

public sealed class ListViewportTests
{
    private static ListViewport Create(int items, int height)
    {
        var viewport = new ListViewport(10);
        viewport.Configure(items, height);
        return viewport;
    }

    [Fact]
    public void Rows_FullAndDrawn()
    {
        var viewport = Create(100, 45);

        Assert.Equal(4, viewport.FullRows);
        Assert.Equal(5, viewport.DrawnRows);
        Assert.Equal(96, viewport.MaxFirstRow);
        Assert.True(viewport.NeedsScrollBar);
    }

    [Fact]
    public void ShortList_NeedsNoScrollBar_AndCannotScroll()
    {
        var viewport = Create(3, 45);

        viewport.ScrollBy(5);

        Assert.False(viewport.NeedsScrollBar);
        Assert.Equal(0, viewport.FirstRow);
        Assert.Null(viewport.GetThumb(new Rectangle(0, 0, 8, 45)));
    }

    [Fact]
    public void ScrollBy_IsClamped()
    {
        var viewport = Create(20, 50);

        viewport.ScrollBy(100);
        Assert.Equal(15, viewport.FirstRow);

        viewport.ScrollBy(-100);
        Assert.Equal(0, viewport.FirstRow);
    }

    [Fact]
    public void Configure_ShrinkingList_ClampsFirstRow()
    {
        var viewport = Create(100, 50);
        viewport.ScrollTo(90);

        viewport.Configure(20, 50);

        Assert.Equal(15, viewport.FirstRow);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 0)]
    [InlineData(10, 1)]
    [InlineData(49, 4)]
    [InlineData(50, -1)]
    [InlineData(-1, -1)]
    public void RowAt_MapsHeightToRow(int y, int expected) => Assert.Equal(expected, Create(20, 50).RowAt(y));

    [Fact]
    public void RowAt_BelowLastItem_IsNone() => Assert.Equal(-1, Create(2, 50).RowAt(25));

    [Fact]
    public void RowAt_UsesFirstRow()
    {
        var viewport = Create(100, 50);
        viewport.ScrollTo(40);

        Assert.Equal(40, viewport.RowAt(0));
        Assert.Equal(44, viewport.RowAt(49));
    }

    [Fact]
    public void EnsureVisible_ScrollsMinimally()
    {
        var viewport = Create(100, 50);

        viewport.EnsureVisible(7);
        Assert.Equal(3, viewport.FirstRow);

        viewport.EnsureVisible(4);
        Assert.Equal(3, viewport.FirstRow);

        viewport.EnsureVisible(1);
        Assert.Equal(1, viewport.FirstRow);

        viewport.EnsureVisible(500);
        Assert.Equal(1, viewport.FirstRow);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 0)]
    [InlineData(5, 1)]
    [InlineData(14, 1)]
    [InlineData(15, 2)]
    [InlineData(1000, 3)]
    [InlineData(-20, 0)]
    public void InsertIndexAt_IsNearestRowBoundary(int y, int expected) => Assert.Equal(expected, Create(3, 50).InsertIndexAt(y));

    [Fact]
    public void GetRowBounds_AccountsForFirstRow()
    {
        var viewport = Create(100, 50);
        viewport.ScrollTo(3);

        Assert.Equal(new Rectangle(0, 20, 80, 10), viewport.GetRowBounds(5, 80));
    }

    [Fact]
    public void Thumb_StartsAtTopAndEndsAtBottom()
    {
        var viewport = Create(100, 50);
        var track = new Rectangle(0, 1, 8, 50);

        var top = viewport.GetThumb(track)!.Value;
        viewport.ScrollTo(viewport.MaxFirstRow);
        var bottom = viewport.GetThumb(track)!.Value;

        Assert.Equal(track.Top, top.Top);
        Assert.Equal(track.Bottom, bottom.Bottom);
        Assert.Equal(top.Height, bottom.Height);
    }

    [Fact]
    public void Thumb_HasMinimumHeight()
    {
        var viewport = Create(100_000, 50);

        Assert.Equal(ListViewport.MinThumbHeight, viewport.GetThumb(new Rectangle(0, 0, 8, 50))!.Value.Height);
    }

    [Fact]
    public void FirstRowFromThumbTop_InvertsThumbPosition()
    {
        var viewport = Create(100, 50);
        var track = new Rectangle(0, 1, 8, 50);
        var height = viewport.GetThumb(track)!.Value.Height;

        Assert.Equal(0, viewport.FirstRowFromThumbTop(track, height, -10));
        Assert.Equal(viewport.MaxFirstRow, viewport.FirstRowFromThumbTop(track, height, 1000));

        viewport.ScrollTo(40);
        var thumbTop = viewport.GetThumb(track)!.Value.Top;
        Assert.InRange(viewport.FirstRowFromThumbTop(track, height, thumbTop), 39, 41);
    }
}
