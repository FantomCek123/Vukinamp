using System.Drawing;
using VuknamP.UI.PlaylistWindow;

namespace VuknamP.Tests.UI;

public sealed class PlaylistWindowLayoutTests
{
    public static TheoryData<int, int> Sizes => new()
    {
        { 275, 148 },
        { 275, 232 },
        { 400, 500 },
        { 600, 300 },
        { 10, 10 },
    };

    private static Rectangle[] Controls(PlaylistWindowAreas areas) =>
    [
        areas.Tabs, areas.List, areas.QueueHeader, areas.Queue,
        areas.AddButton, areas.RemoveButton, areas.EnqueueButton, areas.ListMenuButton, areas.Summary,
    ];

    [Fact]
    public void MinimumSize_FitsDefault()
    {
        Assert.True(PlaylistWindowLayout.MinimumWidth <= PlaylistWindowLayout.DefaultSize.Width);
        Assert.True(PlaylistWindowLayout.MinimumHeight <= PlaylistWindowLayout.DefaultSize.Height);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void AllAreas_AreInsideWindow(int width, int height)
    {
        var areas = PlaylistWindowLayout.Compute(new Size(width, height));
        var window = new Rectangle(0, 0, Math.Max(width, PlaylistWindowLayout.MinimumWidth), Math.Max(height, PlaylistWindowLayout.MinimumHeight));

        foreach (var area in Controls(areas).Append(areas.TitleBar).Append(areas.CloseButton).Append(areas.ClearQueueButton))
        {
            Assert.True(window.Contains(area), area.ToString());
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Areas_DoNotOverlap(int width, int height)
    {
        var areas = PlaylistWindowLayout.Compute(new Size(width, height));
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
    public void List_HasAtLeastMinimumRows_AtMinimumSize()
    {
        var areas = PlaylistWindowLayout.Compute(PlaylistWindowLayout.MinimumSize);

        Assert.True(areas.List.Height >= (3 * PlaylistWindowLayout.RowHeight) + 2);
    }

    [Fact]
    public void Queue_HasFixedHeight_ListAbsorbsResize()
    {
        var small = PlaylistWindowLayout.Compute(new Size(275, 200));
        var large = PlaylistWindowLayout.Compute(new Size(275, 400));

        Assert.Equal(small.Queue.Height, large.Queue.Height);
        Assert.Equal(200, large.List.Height - small.List.Height);
        Assert.Equal(PlaylistWindowLayout.QueueRows, (small.Queue.Height - 2) / PlaylistWindowLayout.RowHeight);
    }

    [Fact]
    public void Compute_BelowMinimum_UsesMinimum() =>
        Assert.Equal(PlaylistWindowLayout.Compute(PlaylistWindowLayout.MinimumSize), PlaylistWindowLayout.Compute(new Size(1, 1)));

    [Fact]
    public void HitTest_CenterOfEachButton_IsThatButton()
    {
        var areas = PlaylistWindowLayout.Compute(PlaylistWindowLayout.DefaultSize);
        (Rectangle Area, PlaylistWindowPart Part)[] expected =
        [
            (areas.CloseButton, PlaylistWindowPart.CloseButton),
            (areas.AddButton, PlaylistWindowPart.AddButton),
            (areas.RemoveButton, PlaylistWindowPart.RemoveButton),
            (areas.EnqueueButton, PlaylistWindowPart.EnqueueButton),
            (areas.ListMenuButton, PlaylistWindowPart.ListMenuButton),
            (areas.ClearQueueButton, PlaylistWindowPart.ClearQueueButton),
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
        var areas = PlaylistWindowLayout.Compute(PlaylistWindowLayout.DefaultSize);

        Assert.Equal(PlaylistWindowPart.TitleBar, PlaylistWindowLayout.HitTest(areas, new Point(60, 5)));
        Assert.Equal(PlaylistWindowPart.None, PlaylistWindowLayout.HitTest(areas, new Point(areas.List.X + 5, areas.List.Y + 5)));
    }
}
