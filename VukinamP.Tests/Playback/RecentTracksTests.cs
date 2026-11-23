using VukinamP.Core.Tracks;
using VukinamP.Playback.Ordering;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class RecentTracksTests
{
    private static readonly TrackId A = Song("A").Id;
    private static readonly TrackId B = Song("B").Id;
    private static readonly TrackId C = Song("C").Id;

    [Fact]
    public void Empty_HasNoTracks()
    {
        Assert.Equal(0, RecentTracks.Empty.Count);
        Assert.Equal(RecentTracks.NotFoundRank, RecentTracks.Empty.RecencyRank(A));
    }

    [Fact]
    public void Add_AppendsAsNewest()
    {
        var recent = RecentTracks.Empty.Add(A).Add(B);

        Assert.Equal<TrackId>([A, B], recent.Items);
    }

    [Fact]
    public void Add_ExistingTrack_MovesToEndWithoutDuplicate()
    {
        var recent = RecentTracks.Empty.Add(A).Add(B).Add(C).Add(A);

        Assert.Equal<TrackId>([B, C, A], recent.Items);
    }

    [Fact]
    public void Add_SameAsNewest_ReturnsSameInstance()
    {
        var recent = RecentTracks.Empty.Add(A);

        Assert.Same(recent, recent.Add(A));
    }

    [Fact]
    public void Add_DoesNotChangeOriginal()
    {
        var original = RecentTracks.Empty.Add(A);

        _ = original.Add(B);

        Assert.Equal<TrackId>([A], original.Items);
    }

    [Fact]
    public void Add_BeyondCapacity_DropsOldest()
    {
        var songs = Songs("S", RecentTracks.Capacity + 1);
        var recent = RecentTracks.Empty;

        foreach (var song in songs)
        {
            recent = recent.Add(song.Id);
        }

        Assert.Equal(RecentTracks.Capacity, recent.Count);
        Assert.Equal(RecentTracks.NotFoundRank, recent.RecencyRank(songs[0].Id));
        Assert.Equal(songs[1].Id, recent.Items[0]);
        Assert.Equal(songs[^1].Id, recent.Items[^1]);
    }

    [Fact]
    public void Constructor_KeepsLastOccurrenceAndNewestTracks()
    {
        var songs = Songs("S", RecentTracks.Capacity + 5).Select(song => song.Id).ToList();
        songs.Add(songs[^1]);

        var recent = new RecentTracks([A, B, A]);
        var trimmed = new RecentTracks(songs);

        Assert.Equal<TrackId>([B, A], recent.Items);
        Assert.Equal(RecentTracks.Capacity, trimmed.Count);
        Assert.Equal(songs[5], trimmed.Items[0]);
        Assert.Equal(songs[^1], trimmed.Items[^1]);
    }

    [Fact]
    public void Constructor_EmptyTrackId_Throws()
    {
        Assert.Throws<ArgumentException>(() => new RecentTracks([A, default]));
    }

    [Fact]
    public void RecencyRank_ZeroForNewest()
    {
        var recent = new RecentTracks([A, B, C]);

        Assert.Equal(0, recent.RecencyRank(C));
        Assert.Equal(1, recent.RecencyRank(B));
        Assert.Equal(2, recent.RecencyRank(A));
    }

    [Fact]
    public void IsAmongLast_RespectsCount()
    {
        var recent = new RecentTracks([A, B, C]);

        Assert.False(recent.IsAmongLast(C, 0));
        Assert.True(recent.IsAmongLast(C, 1));
        Assert.False(recent.IsAmongLast(B, 1));
        Assert.True(recent.IsAmongLast(A, 3));
        Assert.False(recent.IsAmongLast(Song("X").Id, 3));
    }

    [Fact]
    public void Last_ReturnsNewestTracks()
    {
        var recent = new RecentTracks([A, B, C]);

        Assert.Empty(recent.Last(0));
        Assert.Equal(new HashSet<TrackId> { B, C }, recent.Last(2));
        Assert.Equal(new HashSet<TrackId> { A, B, C }, recent.Last(10));
    }

    [Fact]
    public void NegativeCount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RecentTracks.Empty.Last(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RecentTracks.Empty.IsAmongLast(A, -1));
    }
}
