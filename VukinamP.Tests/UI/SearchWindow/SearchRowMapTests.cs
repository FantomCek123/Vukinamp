using VukinamP.Sources.FileSearch;
using VukinamP.UI.SearchWindow;

namespace VukinamP.Tests.UI.SearchWindow;

/// <summary>Redovi liste pretrage sa folderima otvorenim na mestu.</summary>
public sealed class SearchRowMapTests
{
    [Fact]
    public void WithoutExpansions_RowsAreBaseResults()
    {
        var map = new SearchRowMap();

        Assert.Equal(10, map.GetDisplayCount(10));
        Assert.Equal(new SearchRow(3, null, -1), map.Resolve(3));
        Assert.Equal(3, map.ToDisplayIndex(3));
        Assert.Empty(map.GetGroups());
    }

    [Fact]
    public void ExpandedFolder_InsertsItsContentBelowIt()
    {
        var map = new SearchRowMap();
        map.Expand(2, [Item("a"), Item("b")]);

        Assert.Equal(12, map.GetDisplayCount(10));
        Assert.Equal(new SearchRow(1, null, -1), map.Resolve(1));
        Assert.Equal(new SearchRow(2, null, 2), map.Resolve(2));
        Assert.Equal("a", map.Resolve(3).Child!.Item.Name);
        Assert.Equal("b", map.Resolve(4).Child!.Item.Name);
        Assert.Equal(2, map.Resolve(4).PageIndex);
        Assert.Equal(new SearchRow(3, null, -1), map.Resolve(5));
        Assert.Equal(5, map.ToDisplayIndex(3));
        Assert.Equal([(2, 4)], map.GetGroups());
    }

    [Fact]
    public void TwoExpansions_ShiftLaterRows()
    {
        var map = new SearchRowMap();
        map.Expand(5, [Item("x")]);
        map.Expand(1, [Item("a"), Item("b")]);

        Assert.Equal([(1, 3), (7, 8)], map.GetGroups());
        Assert.Equal("x", map.Resolve(8).Child!.Item.Name);
        Assert.Equal(new SearchRow(6, null, -1), map.Resolve(9));
    }

    [Fact]
    public void NestedFolder_OpensAndClosesWithItsContent()
    {
        var map = new SearchRowMap();
        map.Expand(0, [Item("cd1", folder: true), Item("song")]);
        var cd1 = map.Resolve(1).Child!;

        map.Expand(cd1, [Item("t1"), Item("t2")]);
        Assert.True(cd1.IsExpanded);
        Assert.Equal(4, map.ChildCount);
        Assert.Equal(2, map.Resolve(2).Child!.Depth);
        Assert.Equal("song", map.Resolve(4).Child!.Item.Name);

        map.Collapse(cd1);
        Assert.False(cd1.IsExpanded);
        Assert.Equal(2, map.ChildCount);

        map.Collapse(0);
        Assert.False(map.HasExpansions);
        Assert.Equal(0, map.ChildCount);
    }

    private static FileSearchItem Item(string name, bool folder = false) =>
        new(name, @"C:\Muzika", folder, IsDrive: false, folder ? null : 1, null);
}
