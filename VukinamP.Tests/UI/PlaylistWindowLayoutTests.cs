using System.Drawing;
using VukinamP.UI.PlaylistWindow;

namespace VukinamP.Tests.UI;

public sealed class PlaylistWindowLayoutTests
{
    public static TheoryData<int, int, bool> Sizes => new()
    {
        { 275, 148, true },
        { 275, 232, true },
        { 400, 500, true },
        { 600, 300, true },
        { 10, 10, true },
        { 275, 90, false },
        { 275, 232, false },
        { 10, 10, false },
    };

    private static Rectangle[] Controls(PlaylistWindowAreas areas) =>
        new[]
        {
            areas.Tabs, areas.Filter, areas.SortButton, areas.List, areas.QueueHeader, areas.Queue,
            areas.AddButton, areas.RemoveButton, areas.EnqueueButton, areas.ListMenuButton, areas.Summary,
        }.Where(area => !area.IsEmpty).ToArray();

    [Fact]
    public void MinimumSize_FitsDefault_AndQueueNeedsMoreHeight()
    {
        Assert.True(PlaylistWindowLayout.MinimumWidth <= PlaylistWindowLayout.DefaultSize.Width);
        Assert.True(PlaylistWindowLayout.GetMinimumHeight(showQueue: true) <= PlaylistWindowLayout.DefaultSize.Height);
        Assert.True(PlaylistWindowLayout.GetMinimumHeight(showQueue: false) < PlaylistWindowLayout.GetMinimumHeight(showQueue: true));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void AllAreas_AreInsideWindow(int width, int height, bool showQueue)
    {
        var areas = PlaylistWindowLayout.Compute(new Size(width, height), showQueue);
        var minimum = PlaylistWindowLayout.GetMinimumSize(showQueue);
        var window = new Rectangle(0, 0, Math.Max(width, minimum.Width), Math.Max(height, minimum.Height));

        foreach (var area in Controls(areas).Append(areas.TitleBar).Append(areas.CloseButton))
        {
            Assert.True(window.Contains(area), area.ToString());
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Areas_DoNotOverlap(int width, int height, bool showQueue)
    {
        var areas = PlaylistWindowLayout.Compute(new Size(width, height), showQueue);
        var all = Controls(areas).Append(areas.TitleBar).ToArray();

        for (var i = 0; i < all.Length; i++)
        {
            for (var j = i + 1; j < all.Length; j++)
            {
                Assert.False(all[i].IntersectsWith(all[j]), $"{all[i]} i {all[j]} se preklapaju.");
            }
        }
    }

    [Fact]
    public void HiddenQueue_HasNoQueueAreas_AndListGrows()
    {
        var size = PlaylistWindowLayout.DefaultSize;
        var shown = PlaylistWindowLayout.Compute(size, showQueue: true);
        var hidden = PlaylistWindowLayout.Compute(size, showQueue: false);

        Assert.True(hidden.Queue.IsEmpty);
        Assert.True(hidden.QueueHeader.IsEmpty);
        Assert.True(hidden.HideQueueButton.IsEmpty);
        Assert.True(hidden.List.Height > shown.List.Height);
        Assert.Equal(PlaylistWindowPart.None, PlaylistWindowLayout.HitTest(hidden, shown.HideQueueButton.Location + new Size(2, 2)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void List_HasAtLeastMinimumRows_AtMinimumSize(bool showQueue)
    {
        var areas = PlaylistWindowLayout.Compute(PlaylistWindowLayout.GetMinimumSize(showQueue), showQueue);

        Assert.True(areas.List.Height >= (3 * PlaylistWindowLayout.RowHeight) + 2);
    }

    [Fact]
    public void Queue_HasFixedHeight_ListAbsorbsResize()
    {
        var small = PlaylistWindowLayout.Compute(new Size(275, 200), showQueue: true);
        var large = PlaylistWindowLayout.Compute(new Size(275, 400), showQueue: true);

        Assert.Equal(small.Queue.Height, large.Queue.Height);
        Assert.Equal(200, large.List.Height - small.List.Height);
        Assert.Equal(PlaylistWindowLayout.QueueRows, (small.Queue.Height - 2) / PlaylistWindowLayout.RowHeight);
    }

    [Fact]
    public void TextScale_DoublesTabsFilterListAndQueue_ButNotButtons()
    {
        var size = new Size(275, 400);
        var normal = PlaylistWindowLayout.Compute(size, showQueue: true);
        var large = PlaylistWindowLayout.Compute(size, showQueue: true, textScale: 2);

        Assert.Equal(2 * normal.Tabs.Height, large.Tabs.Height);
        Assert.Equal(2 * normal.Filter.Height, large.Filter.Height);
        Assert.Equal(2 * normal.Queue.Height, large.Queue.Height);
        Assert.Equal(2 * normal.QueueHeader.Height, large.QueueHeader.Height);
        Assert.Equal(normal.AddButton, large.AddButton);
        Assert.Equal(normal.TitleBar, large.TitleBar);
        Assert.Equal(large.Tabs.Bottom + 2, large.Filter.Top);
        Assert.Equal(large.Filter.Bottom + 2, large.List.Top);
        Assert.Equal(PlaylistWindowLayout.QueueRows, (large.Queue.Height - 4) / (2 * PlaylistWindowLayout.RowHeight));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TextScale_MinimumSize_KeepsThreeLargeRows(bool showQueue)
    {
        var minimum = PlaylistWindowLayout.GetMinimumSize(showQueue, textScale: 2);
        var areas = PlaylistWindowLayout.Compute(minimum, showQueue, textScale: 2);

        Assert.True(minimum.Height > PlaylistWindowLayout.GetMinimumHeight(showQueue));
        Assert.True(areas.List.Height >= 2 * ((3 * PlaylistWindowLayout.RowHeight) + 2));
        Assert.True(areas.List.Bottom < areas.AddButton.Top);
    }

    [Fact]
    public void Compute_BelowMinimum_UsesMinimum() =>
        Assert.Equal(
            PlaylistWindowLayout.Compute(PlaylistWindowLayout.GetMinimumSize(showQueue: true), showQueue: true),
            PlaylistWindowLayout.Compute(new Size(1, 1), showQueue: true));

    [Fact]
    public void HitTest_CenterOfEachButton_IsThatButton()
    {
        var areas = PlaylistWindowLayout.Compute(PlaylistWindowLayout.DefaultSize, showQueue: true);
        (Rectangle Area, PlaylistWindowPart Part)[] expected =
        [
            (areas.CloseButton, PlaylistWindowPart.CloseButton),
            (areas.AddButton, PlaylistWindowPart.AddButton),
            (areas.RemoveButton, PlaylistWindowPart.RemoveButton),
            (areas.EnqueueButton, PlaylistWindowPart.EnqueueButton),
            (areas.ListMenuButton, PlaylistWindowPart.ListMenuButton),
            (areas.HideQueueButton, PlaylistWindowPart.HideQueueButton),
        ];

        foreach (var (area, part) in expected)
        {
            var center = new Point(area.X + (area.Width / 2), area.Y + (area.Height / 2));
            Assert.Equal(part, PlaylistWindowLayout.HitTest(areas, center));
        }
    }

    [Fact]
    public void HitTest_TitleBarOutsideClose_IsTitleBar_AndListIsNone()
    {
        var areas = PlaylistWindowLayout.Compute(PlaylistWindowLayout.DefaultSize, showQueue: false);

        Assert.Equal(PlaylistWindowPart.TitleBar, PlaylistWindowLayout.HitTest(areas, new Point(60, 5)));
        Assert.Equal(PlaylistWindowPart.None, PlaylistWindowLayout.HitTest(areas, new Point(areas.List.X + 5, areas.List.Y + 5)));
    }
}
