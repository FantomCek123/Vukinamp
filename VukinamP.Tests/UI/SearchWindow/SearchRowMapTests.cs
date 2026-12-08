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

    [Fact]
    public void FolderScope_OutsideOpenFolders_IsEverything()
    {
        var map = new SearchRowMap();
        map.Expand(2, [Item("a"), Item("b")]);

        Assert.Null(map.GetFolderScope(0));
        Assert.Null(map.GetFolderScope(5));
        Assert.Null(new SearchRowMap().GetFolderScope(3));
    }

    [Fact]
    public void FolderScope_OnOpenFolder_IsItsContent()
    {
        var map = new SearchRowMap();
        map.Expand(5, [Item("x")]);
        map.Expand(2, [Item("a"), Item("b"), Item("c")]);

        Assert.Equal([(3, 5)], map.GetFolderScope(2));
        Assert.Equal([(9, 9)], map.GetFolderScope(8));
    }

    [Fact]
    public void FolderScope_OnItemInOpenFolder_IsItsFolderWithoutOpenSubfolderContent()
    {
        var map = new SearchRowMap();
        map.Expand(0, [Item("cd1", folder: true), Item("song"), Item("cd2", folder: true)]);
        var cd1 = map.Resolve(1).Child!;
        map.Expand(cd1, [Item("t1"), Item("t2")]);

        // Redovi: 0 folder, 1 cd1, 2 t1, 3 t2, 4 song, 5 cd2.
        Assert.Equal([(1, 1), (4, 5)], map.GetFolderScope(4));
        Assert.Equal([(1, 1), (4, 5)], map.GetFolderScope(0));
        Assert.Equal([(2, 3)], map.GetFolderScope(1));
        Assert.Equal([(2, 3)], map.GetFolderScope(3));
    }

    [Fact]
    public void FolderScope_EmptyOpenFolder_IsEmpty()
    {
        var map = new SearchRowMap();
        map.Expand(1, []);

        Assert.Empty(map.GetFolderScope(1)!);
    }

    private static FileSearchItem Item(string name, bool folder = false) =>
        new(name, @"C:\Muzika", folder, IsDrive: false, folder ? null : 1, null);
}
