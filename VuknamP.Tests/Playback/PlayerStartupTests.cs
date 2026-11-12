using VuknamP.Playback.History;
using VuknamP.Playback.Player;
using VuknamP.Playback.Playlists;
using VuknamP.Playback.Queueing;
using VuknamP.Playback.Selection;
using VuknamP.Playback.Session;
using static VuknamP.Tests.Playback.TestTracks;

namespace VuknamP.Tests.Playback;

public sealed class PlayerStartupTests
{
    [Fact]
    public void GetKnownTracks_PlaylistsThenQueueOnlyTracks_EachOnce()
    {
        var a = Song("a") with { Title = "A from M3U" };
        var b = Song("b");
        var c = Song("c");
        var queued = Song("queued");
        var startup = Startup(
            [PlaylistOf("p1", a, b), PlaylistOf("p2", b, c)],
            queue: [Song("a"), queued]);

        var tracks = startup.GetKnownTracks();

        Assert.Equal([a.Id, b.Id, c.Id, queued.Id], tracks.Select(track => track.Id));
        // Pesma iz plejliste nosi metapodatke iz M3U; queue iz sesije zna samo lokaciju.
        Assert.Equal("A from M3U", tracks[0].Title);
    }

    [Fact]
    public void GetKnownTracks_LastPlayedTrackIsFirst_WithPlaylistVersion()
    {
        var a = Song("a");
        var b = Song("b") with { Title = "B" };
        var startup = Startup([PlaylistOf("p", a, b)], history: [Song("b")]);

        var tracks = startup.GetKnownTracks();

        Assert.Equal([b, a], tracks);
    }

    [Fact]
    public void GetKnownTracks_LastPlayedTrackNotInPlaylistsOrQueue_IsNotAdded()
    {
        var a = Song("a");
        var startup = Startup([PlaylistOf("p", a)], history: [Song("gone")]);

        Assert.Equal([a], startup.GetKnownTracks());
    }

    [Fact]
    public void GetKnownTracks_Empty_IsEmpty() =>
        Assert.Empty(PlayerStartup.Empty.GetKnownTracks());

    private static PlayerStartup Startup(
        Playlist[] playlists,
        VuknamP.Core.Tracks.Track[]? queue = null,
        VuknamP.Core.Tracks.Track[]? history = null)
    {
        var historyTracks = history ?? [];
        var selection = TrackSelectionState.Empty with
        {
            Queue = new PlayQueue(queue ?? []),
            History = new PlaybackHistory(historyTracks, historyTracks.Length - 1),
        };

        return new PlayerStartup(new PlaylistSet(playlists), PlaybackSessionState.Initial with { Selection = selection });
    }
}
