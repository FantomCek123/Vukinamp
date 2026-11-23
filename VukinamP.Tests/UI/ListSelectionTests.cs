using System.Collections.Immutable;
using VukinamP.Core.Tracks;
using VukinamP.UI.PlaylistWindow;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.UI;

public sealed class ListSelectionTests
{
    private static readonly Track[] Tracks = Songs("t", 6);

    private static ListSelection Create(params Track[] tracks)
    {
        var selection = new ListSelection();
        selection.SetItems([.. tracks]);
        return selection;
    }

    private static int[] Selected(ListSelection selection) =>
        [.. Enumerable.Range(0, selection.Count).Where(selection.IsSelected)];

    [Fact]
    public void Click_Plain_SelectsOnlyThatRow()
    {
        var selection = Create(Tracks);

        selection.Click(1, ctrl: false, shift: false);
        selection.Click(3, ctrl: false, shift: false);

        Assert.Equal([3], Selected(selection));
        Assert.Equal(3, selection.CaretIndex);
    }

    [Fact]
    public void Click_Ctrl_TogglesRow()
    {
        var selection = Create(Tracks);

        selection.Click(1, false, false);
        selection.Click(3, ctrl: true, shift: false);
        selection.Click(1, ctrl: true, shift: false);

        Assert.Equal([3], Selected(selection));
    }

    [Fact]
    public void Click_Shift_SelectsRangeFromAnchor_AnchorStays()
    {
        var selection = Create(Tracks);

        selection.Click(2, false, false);
        selection.Click(4, ctrl: false, shift: true);
        Assert.Equal([2, 3, 4], Selected(selection));

        selection.Click(0, ctrl: false, shift: true);
        Assert.Equal([0, 1, 2], Selected(selection));
    }

    [Fact]
    public void Click_CtrlShift_AddsRangeToExistingSelection()
    {
        var selection = Create(Tracks);

        selection.Click(0, false, false);
        selection.Click(3, ctrl: true, shift: false);
        selection.Click(5, ctrl: true, shift: true);

        Assert.Equal([0, 3, 4, 5], Selected(selection));
    }

    [Fact]
    public void Click_OutOfRange_IsIgnored()
    {
        var selection = Create(Tracks);

        selection.Click(-1, false, false);
        selection.Click(6, false, false);

        Assert.Equal(0, selection.SelectedCount);
    }

    [Fact]
    public void MoveCaret_ClampsToList_AndExtendsWithShift()
    {
        var selection = Create(Tracks);

        selection.MoveCaret(-5, extend: false);
        Assert.Equal([0], Selected(selection));

        selection.MoveCaret(2, extend: true);
        Assert.Equal([0, 1, 2], Selected(selection));

        selection.MoveCaret(100, extend: false);
        Assert.Equal([5], Selected(selection));
    }

    [Fact]
    public void MoveCaret_EmptyList_DoesNothing()
    {
        var selection = Create();

        selection.MoveCaret(0, false);

        Assert.Equal(0, selection.SelectedCount);
        Assert.Equal(ListSelection.NoIndex, selection.CaretIndex);
    }

    [Fact]
    public void EnsureSelected_KeepsExistingSelectionWhenRowIsInIt()
    {
        var selection = Create(Tracks);
        selection.Click(1, false, false);
        selection.Click(3, ctrl: true, shift: false);

        selection.EnsureSelected(1);
        Assert.Equal([1, 3], Selected(selection));

        selection.EnsureSelected(5);
        Assert.Equal([5], Selected(selection));
    }

    [Fact]
    public void SelectAll_SelectsEveryRow()
    {
        var selection = Create(Tracks);

        selection.SelectAll();

        Assert.Equal(6, selection.SelectedCount);
        Assert.Equal(0, selection.CaretIndex);
    }

    [Fact]
    public void GetSelectedTracks_ReturnsListOrder()
    {
        var selection = Create(Tracks);
        selection.Click(4, false, false);
        selection.Click(1, ctrl: true, shift: false);

        Assert.Equal([Tracks[1], Tracks[4]], selection.GetSelectedTracks());
        Assert.Equal([Tracks[1].Id, Tracks[4].Id], selection.GetSelectedIds());
    }

    [Fact]
    public void SetItems_Reordered_KeepsSelectionById()
    {
        var selection = Create(Tracks);
        selection.Click(0, false, false);

        selection.SetItems([.. Tracks.Reverse()]);

        Assert.Equal([5], Selected(selection));
        Assert.Equal(5, selection.CaretIndex);
    }

    [Fact]
    public void SetItems_SelectedRemoved_SelectsRowAtCaretPosition()
    {
        var selection = Create(Tracks);
        selection.Click(2, false, false);

        selection.SetItems([.. Tracks.Where((_, index) => index != 2)]);

        Assert.Equal([2], Selected(selection));
        Assert.Equal(Tracks[3].Id, selection.GetSelectedIds().Single());
    }

    [Fact]
    public void SetItems_LastRowRemoved_SelectsNewLastRow()
    {
        var selection = Create(Tracks);
        selection.Click(5, false, false);

        selection.SetItems([.. Tracks.Take(5)]);

        Assert.Equal([4], Selected(selection));
    }

    [Fact]
    public void SetItems_EverythingRemoved_ClearsSelection()
    {
        var selection = Create(Tracks);
        selection.Click(2, false, false);

        selection.SetItems(ImmutableArray<Track>.Empty);

        Assert.Equal(0, selection.SelectedCount);
        Assert.Equal(ListSelection.NoIndex, selection.CaretIndex);
    }

    [Fact]
    public void SetItems_NothingWasSelected_StaysUnselected()
    {
        var selection = Create(Tracks);

        selection.SetItems([.. Tracks.Take(3)]);

        Assert.Equal(0, selection.SelectedCount);
    }

    [Fact]
    public void Reset_ClearsSelectionAndCaret()
    {
        var selection = Create(Tracks);
        selection.Click(2, false, false);

        selection.Reset();

        Assert.Equal(0, selection.SelectedCount);
        Assert.Equal(ListSelection.NoIndex, selection.CaretIndex);
    }
}
