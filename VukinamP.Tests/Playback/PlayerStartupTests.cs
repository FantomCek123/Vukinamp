using VukinamP.Playback.History;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Session;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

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
        VukinamP.Core.Tracks.Track[]? queue = null,
        VukinamP.Core.Tracks.Track[]? history = null)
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
