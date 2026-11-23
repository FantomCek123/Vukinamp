using VukinamP.Playback.Ordering;
using VukinamP.Playback.Playlists;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class SequentialTrackOrderPolicyTests
{
    private static readonly SequentialTrackOrderPolicy Policy = SequentialTrackOrderPolicy.Instance;

    private static TrackOrderPick PickNext(Playlist playlist, PlaylistCycle cycle) =>
        Policy.Pick(playlist, cycle, RecentTracks.Empty, TrackOrderOptions.Default);

    /// <summary>Bira dok ima pesama (najviše <paramref name="maxPicks"/>), uz označavanje odsviranih; vraća naslove.</summary>
    private static List<string> PickAll(Playlist playlist, ref PlaylistCycle cycle, int maxPicks = int.MaxValue)
    {
        var titles = new List<string>();
        while (titles.Count < maxPicks && PickNext(playlist, cycle).Track is { } track)
        {
            titles.Add(Title(track));
            cycle = cycle.MarkPlayed(track.Id, picked: true);
        }

        return titles;
    }

    [Fact]
    public void PicksInPlaylistOrder_ThenNothing()
    {
        var playlist = PlaylistOf("A", 4);
        var cycle = PlaylistCycle.Empty;

        var titles = PickAll(playlist, ref cycle);

        Assert.Equal(["A1", "A2", "A3", "A4"], titles);
        Assert.False(PickNext(playlist, cycle).HasTrack);
        Assert.False(PickNext(playlist, cycle).StartsNewCycle);
    }

    [Fact]
    public void CanPick_OnlyWhilePlaylistHasUnplayedTracks()
    {
        var playlist = PlaylistOf("A", 2);
        var cycle = PlaylistCycle.Empty;

        Assert.True(Policy.CanPick(playlist, cycle));

        PickAll(playlist, ref cycle);

        Assert.False(Policy.CanPick(playlist, cycle));
        Assert.False(Policy.CanPick(PlaylistOf("Prazna"), PlaylistCycle.Empty));
    }

    [Fact]
    public void EmptyPlaylist_PicksNothing()
    {
        Assert.Same(TrackOrderPick.None, PickNext(PlaylistOf("Prazna"), PlaylistCycle.Empty));
    }

    [Fact]
    public void Reorder_ContinuesAfterLastPicked_ThenWrapsToEarlierUnplayed()
    {
        var songs = Songs("S", 5);
        var playlist = PlaylistOf("A", songs);
        var cycle = PlaylistCycle.Empty;
        PickAll(playlist, ref cycle, maxPicks: 2);

        // Novi redosled: S3 S2 S5 S1 S4; poslednja izabrana je S2.
        var reordered = PlaylistOf("A", songs[2], songs[1], songs[4], songs[0], songs[3]);
        var titles = PickAll(reordered, ref cycle);

        Assert.Equal(["S5", "S4", "S3"], titles);
    }

    [Fact]
    public void AddedTrack_AfterAnchor_IsNext()
    {
        var playlist = PlaylistOf("A", 3);
        var cycle = PlaylistCycle.Empty;
        PickAll(playlist, ref cycle, maxPicks: 1);

        var titles = PickAll(playlist.Insert(1, Song("X")), ref cycle);

        Assert.Equal(["X", "A2", "A3"], titles);
    }

    [Fact]
    public void AddedTrack_BeforeAnchor_IsPlayedAfterWrap()
    {
        var playlist = PlaylistOf("A", 3);
        var cycle = PlaylistCycle.Empty;
        PickAll(playlist, ref cycle, maxPicks: 1);

        var titles = PickAll(playlist.Insert(0, Song("X")), ref cycle);

        Assert.Equal(["A2", "A3", "X"], titles);
    }

    [Fact]
    public void RemovedAnchor_StartsFromFirstUnplayed()
    {
        var songs = Songs("S", 4);
        var playlist = PlaylistOf("A", songs);
        var cycle = PlaylistCycle.Empty
            .MarkPlayed(songs[0].Id, picked: true)
            .MarkPlayed(songs[2].Id, picked: true);

        var withoutAnchor = playlist.Remove(songs[2].Id);
        cycle = cycle.Reconcile(withoutAnchor);

        Assert.Equal(["S2", "S4"], PickAll(withoutAnchor, ref cycle));
    }

    [Fact]
    public void AnchorFromShufflePick_ContinuesAfterIt()
    {
        var songs = Songs("S", 5);
        var playlist = PlaylistOf("A", songs);
        var cycle = PlaylistCycle.Empty.MarkPlayed(songs[2].Id, picked: true);

        Assert.Equal(["S4", "S5", "S1", "S2"], PickAll(playlist, ref cycle));
    }

    [Fact]
    public void TrackPlayedFromAnotherPlaylist_IsSkipped()
    {
        var songs = Songs("S", 3);
        var playlist = PlaylistOf("A", songs);
        var cycle = PlaylistCycle.Empty.MarkPlayed(songs[1].Id, picked: false);

        Assert.Equal(["S1", "S3"], PickAll(playlist, ref cycle));
    }

    [Fact]
    public void IgnoresAntiRepeat()
    {
        var songs = Songs("S", 2);
        var playlist = PlaylistOf("A", songs);
        var recent = new RecentTracks(songs.Select(song => song.Id));

        var pick = Policy.Pick(playlist, PlaylistCycle.Empty, recent, TrackOrderOptions.Default);

        Assert.Equal(songs[0], pick.Track);
    }

    [Fact]
    public void NeverStartsNewCycle()
    {
        var playlist = PlaylistOf("A", 3);
        var cycle = PlaylistCycle.Empty;
        var picks = new List<TrackOrderPick>();

        while (PickNext(playlist, cycle) is { Track: { } track } pick)
        {
            picks.Add(pick);
            cycle = cycle.MarkPlayed(track.Id, picked: true);
        }

        Assert.Equal(3, picks.Count);
        Assert.All(picks, pick => Assert.False(pick.StartsNewCycle));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var playlist = PlaylistOf("A", 1);

        Assert.Throws<ArgumentNullException>(() => Policy.Pick(null!, PlaylistCycle.Empty, RecentTracks.Empty, TrackOrderOptions.Default));
        Assert.Throws<ArgumentNullException>(() => Policy.Pick(playlist, null!, RecentTracks.Empty, TrackOrderOptions.Default));
        Assert.Throws<ArgumentNullException>(() => Policy.Pick(playlist, PlaylistCycle.Empty, null!, TrackOrderOptions.Default));
        Assert.Throws<ArgumentNullException>(() => Policy.Pick(playlist, PlaylistCycle.Empty, RecentTracks.Empty, null!));
    }
}
