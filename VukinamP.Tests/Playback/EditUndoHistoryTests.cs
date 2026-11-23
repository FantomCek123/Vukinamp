using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

/// <summary>Istorija za Ctrl+Z: nekoliko koraka, grupisanje brzih izmena, najstariji korak ispada.</summary>
public sealed class EditUndoHistoryTests
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    [Fact]
    public void Undo_ReturnsStatesNewestFirst()
    {
        var history = new EditUndoHistory();
        var first = State("a");
        var second = State("b");

        history.Record(first, Second);
        history.Record(second, 3 * Second);

        Assert.True(history.TryUndo(out var undone));
        Assert.Same(second, undone);
        Assert.True(history.TryUndo(out undone));
        Assert.Same(first, undone);
        Assert.False(history.TryUndo(out undone));
        Assert.Null(undone);
    }

    [Fact]
    public void EditsWithinWindow_KeepStateBeforeFirst()
    {
        var history = new EditUndoHistory();
        var before = State("a");

        history.Record(before, Second);
        history.Record(State("b"), Second + TimeSpan.FromMilliseconds(200));
        history.Record(State("c"), Second + TimeSpan.FromMilliseconds(400));

        Assert.Equal(1, history.Count);
        Assert.True(history.TryUndo(out var undone));
        Assert.Same(before, undone);
    }

    [Fact]
    public void OverCapacity_OldestIsDropped()
    {
        var history = new EditUndoHistory(capacity: 2);
        var states = Enumerable.Range(0, 3).Select(i => State($"s{i}")).ToArray();

        for (var i = 0; i < states.Length; i++)
        {
            history.Record(states[i], i * 10 * Second);
        }

        Assert.Equal(2, history.Count);
        history.TryUndo(out _);
        Assert.True(history.TryUndo(out var oldest));
        Assert.Same(states[1], oldest);
    }

    [Fact]
    public void AfterUndo_NextEditIsNewStep()
    {
        var history = new EditUndoHistory();
        history.Record(State("a"), Second);
        history.TryUndo(out _);

        history.Record(State("b"), Second + TimeSpan.FromMilliseconds(100));

        Assert.Equal(1, history.Count);
    }

    private static EditUndoState State(string name) =>
        new(new PlaylistSet([PlaylistOf(name, 1)]), PlayQueue.Empty);
}
