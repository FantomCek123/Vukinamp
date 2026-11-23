using VukinamP.Core.Playlists;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Transitions;

namespace VukinamP.Tests.Playback;

public sealed class TransitionWeightsTests
{
    private static readonly TransitionSchedule Schedule = TransitionSchedule.Default;

    private static readonly Playlist First = Playlist("a");
    private static readonly Playlist Second = Playlist("b");
    private static readonly Playlist Empty = new(PlaylistId.New(), "prazna", []);

    [Fact]
    public void WhileTransitionRuns_CurveDecides_OpenPlaylistIgnored()
    {
        var playlists = new PlaylistSet([First, Second]);
        var elapsed = TimeSpan.FromMinutes(15);

        Assert.Equal(Schedule.GetWeights(elapsed, 2), TransitionWeights.Get(Schedule, elapsed, playlists, Second.Id));
        Assert.False(TransitionWeights.IsOpenPlaylistInCharge(Schedule, elapsed, playlists, Second.Id));
    }

    [Fact]
    public void AfterTheEnd_OpenPlaylistDecides()
    {
        var playlists = new PlaylistSet([First, Second]);
        var elapsed = Schedule.Duration + TimeSpan.FromHours(1);

        Assert.Equal([1.0, 0.0], TransitionWeights.Get(Schedule, elapsed, playlists, First.Id));
        Assert.True(TransitionWeights.IsOpenPlaylistInCharge(Schedule, elapsed, playlists, First.Id));
    }

    [Fact]
    public void TurnedOff_OpenPlaylistDecides_EvenBeforeTheEnd()
    {
        var playlists = new PlaylistSet([First, Second]);
        var elapsed = TimeSpan.FromMinutes(5);

        Assert.Equal([0.0, 1.0], TransitionWeights.Get(Schedule, elapsed, playlists, Second.Id, isEnabled: false));
        Assert.True(TransitionWeights.IsOpenPlaylistInCharge(Schedule, elapsed, playlists, Second.Id, isEnabled: false));
    }

    [Fact]
    public void AfterTheEnd_WithoutOpenPlaylist_UnknownOrEmpty_CurveDecides()
    {
        var playlists = new PlaylistSet([First, Empty]);
        var end = Schedule.Duration;
        var curve = Schedule.GetWeights(end, 2);

        Assert.Equal(curve, TransitionWeights.Get(Schedule, end, playlists, openPlaylistId: null));
        Assert.Equal(curve, TransitionWeights.Get(Schedule, end, playlists, PlaylistId.New()));
        Assert.Equal(curve, TransitionWeights.Get(Schedule, end, playlists, Empty.Id));
    }

    private static Playlist Playlist(string name) =>
        new(PlaylistId.New(), name, [new Track(LocalFileLocation.FromPath($@"C:\Muzika\{name}1.mp3"))]);
}
