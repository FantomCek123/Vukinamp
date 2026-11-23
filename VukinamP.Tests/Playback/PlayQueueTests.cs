using VukinamP.Core.Tracks;
using VukinamP.Playback.Queueing;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class PlayQueueTests
{
    private static readonly Track A = Song("A");
    private static readonly Track B = Song("B");
    private static readonly Track C = Song("C");

    private static PlayQueue QueueOf(params Track[] tracks) => new(tracks);

    private static List<string> Titles(PlayQueue queue) => [.. queue.Tracks.Select(Title)];

    [Fact]
    public void Empty_HasNoFirstTrack()
    {
        Assert.True(PlayQueue.Empty.IsEmpty);
        Assert.Null(PlayQueue.Empty.First);
    }

    [Fact]
    public void Constructor_Duplicates_KeepsFirst()
    {
        Assert.Equal(["A", "B"], Titles(QueueOf(A, B, A)));
    }

    [Fact]
    public void Enqueue_AddsToEnd_FirstStaysFirst()
    {
        var queue = PlayQueue.Empty.Enqueue(A).Enqueue(B);

        Assert.Equal(["A", "B"], Titles(queue));
        Assert.Same(A, queue.First);
    }

    [Fact]
    public void Enqueue_TrackAlreadyInQueue_IsIgnored()
    {
        var queue = QueueOf(A, B);

        Assert.Same(queue, queue.Enqueue(A));
    }

    [Fact]
    public void EnqueueRange_SkipsTracksAlreadyInQueue()
    {
        var queue = QueueOf(A).EnqueueRange([B, A, C]);

        Assert.Equal(["A", "B", "C"], Titles(queue));
    }

    [Fact]
    public void Insert_AtZero_PlaysNext()
    {
        var queue = QueueOf(A, B).Insert(0, C);

        Assert.Same(C, queue.First);
        Assert.Equal(["C", "A", "B"], Titles(queue));
    }

    [Fact]
    public void Remove_ByTrackId_RemovesThatTrack()
    {
        var queue = QueueOf(A, B, C).Remove(B.Id);

        Assert.Equal(["A", "C"], Titles(queue));
        Assert.False(queue.Contains(B.Id));
    }

    [Fact]
    public void Remove_UnknownTrack_ReturnsSameInstance()
    {
        var queue = QueueOf(A);

        Assert.Same(queue, queue.Remove(B.Id));
    }

    [Fact]
    public void Move_ChangesOrder()
    {
        var queue = QueueOf(A, B, C).Move(2, 0);

        Assert.Equal(["C", "A", "B"], Titles(queue));
        Assert.Equal(0, queue.IndexOf(C.Id));
    }

    [Fact]
    public void Move_IndexOutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QueueOf(A, B).Move(0, 2));
    }

    [Fact]
    public void RemoveFirst_DropsFirstTrack()
    {
        var queue = QueueOf(A, B).RemoveFirst();

        Assert.Equal(["B"], Titles(queue));
        Assert.Same(B, queue.First);
    }

    [Fact]
    public void RemoveFirst_LastTrack_ReturnsEmpty()
    {
        Assert.Same(PlayQueue.Empty, QueueOf(A).RemoveFirst());
    }

    [Fact]
    public void RemoveFirst_EmptyQueue_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => PlayQueue.Empty.RemoveFirst());
    }

    [Fact]
    public void Clear_ReturnsEmpty()
    {
        Assert.Same(PlayQueue.Empty, QueueOf(A, B).Clear());
        Assert.Same(PlayQueue.Empty, PlayQueue.Empty.Clear());
    }

    [Fact]
    public void Changes_DoNotAffectOriginal()
    {
        var original = QueueOf(A, B);

        _ = original.Enqueue(C).Remove(A.Id).RemoveFirst();

        Assert.Equal(["A", "B"], Titles(original));
    }

    [Fact]
    public void MoveRange_MovesGroupToEnd_KeepingOrder()
    {
        var queue = QueueOf(A, B, C);

        Assert.Equal(["C", "A", "B"], Titles(queue.MoveRange([A.Id, B.Id], 3)));
    }

    [Fact]
    public void MoveRange_NoChange_ReturnsSameQueue()
    {
        var queue = QueueOf(A, B);

        Assert.Same(queue, queue.MoveRange([A.Id], 0));
    }
}
