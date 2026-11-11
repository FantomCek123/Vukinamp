using System.Collections.Immutable;
using VuknamP.Core.Playlists;
using VuknamP.Playback.Selection;
using VuknamP.Playback.Session;
using VuknamP.Playback.Transitions;

namespace VuknamP.Tests.Playback;

public sealed class PlaybackSessionStateTests
{
    private const string PlaylistPath = @"C:\Playlists\a.m3u8";

    [Fact]
    public void Initial_IsEmptyStart()
    {
        var state = PlaybackSessionState.Initial;

        Assert.Empty(state.Playlists);
        Assert.Same(TransitionClockState.Initial, state.Transition);
        Assert.Same(TrackSelectionState.Empty, state.Selection);
        Assert.Equal(default, state.Modes);
        Assert.Equal(TimeSpan.Zero, state.ResumePosition);
    }

    [Fact]
    public void Playlists_DuplicateId_Throws()
    {
        var id = PlaylistId.New();

        Assert.Throws<ArgumentException>(() => PlaybackSessionState.Initial with
        {
            Playlists = [new SessionPlaylist(id, PlaylistPath), new SessionPlaylist(id, @"C:\Playlists\b.m3u8")],
        });
    }

    [Fact]
    public void Playlists_Default_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PlaybackSessionState.Initial with { Playlists = default });
    }

    [Fact]
    public void Playlists_NullItem_Throws()
    {
        Assert.Throws<ArgumentException>(() => PlaybackSessionState.Initial with { Playlists = [null!] });
    }

    [Fact]
    public void NullParts_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => PlaybackSessionState.Initial with { Transition = null! });
        Assert.Throws<ArgumentNullException>(() => PlaybackSessionState.Initial with { Selection = null! });
    }

    [Fact]
    public void ResumePosition_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PlaybackSessionState.Initial with { ResumePosition = TimeSpan.FromSeconds(-1) });
    }

    [Fact]
    public void SessionPlaylist_RelativePath_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SessionPlaylist(PlaylistId.New(), @"Playlists\a.m3u8"));
    }

    [Fact]
    public void SessionPlaylist_EmptyId_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SessionPlaylist(default, PlaylistPath));
    }

    [Fact]
    public void Equality_SameParts_AreEqual()
    {
        var playlists = ImmutableArray.Create(new SessionPlaylist(PlaylistId.New(), PlaylistPath));
        var first = PlaybackSessionState.Initial with { Playlists = playlists, ResumePosition = TimeSpan.FromSeconds(3) };
        var second = PlaybackSessionState.Initial with { Playlists = playlists, ResumePosition = TimeSpan.FromSeconds(3) };

        Assert.Equal(first, second);
        Assert.NotEqual(first, second with { ResumePosition = TimeSpan.FromSeconds(4) });
    }

    [Theory]
    [InlineData(4)]
    [InlineData(601)]
    public void SaveOptions_IntervalOutOfRange_Throws(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SessionSaveOptions { Interval = TimeSpan.FromSeconds(seconds) });
    }

    [Fact]
    public void SaveOptions_DefaultIsThirtySeconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), SessionSaveOptions.Default.Interval);
    }
}
