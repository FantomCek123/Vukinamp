using Microsoft.Extensions.Time.Testing;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.UI.MediaControls;

namespace VukinamP.Tests.UI.MediaControls;

public sealed class MediaControlsBridgeTests
{
    private static readonly Track Song = new(LocalFileLocation.FromPath(@"C:\Music\Pesma.mp3"))
    {
        Title = "Ćaletova pesma",
        Artist = "Đorđe Balašević",
        Duration = TimeSpan.FromMinutes(4),
    };

    private static readonly Track Other = new(LocalFileLocation.FromPath(@"C:\Music\Druga.mp3"));

    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void State_FromSnapshot()
    {
        Assert.Equal(MediaControlsState.Closed, MediaControlsState.From(Snapshot(PlayerStatus.Stopped, noTrack: true)));

        var playing = MediaControlsState.From(Snapshot(PlayerStatus.Playing));
        Assert.Equal(MediaPlaybackState.Playing, playing.State);
        Assert.Equal("Ćaletova pesma", playing.Title);
        Assert.Equal("Đorđe Balašević", playing.Artist);
        Assert.True(playing.CanPause);
        Assert.True(playing.CanStop);
        Assert.True(playing.CanNext);
        Assert.True(playing.CanPrevious);

        var paused = MediaControlsState.From(Snapshot(PlayerStatus.Paused));
        Assert.Equal(MediaPlaybackState.Paused, paused.State);
        Assert.False(paused.CanPause);
        Assert.True(paused.CanStop);

        var stopped = MediaControlsState.From(Snapshot(PlayerStatus.Stopped));
        Assert.Equal(MediaPlaybackState.Stopped, stopped.State);
        Assert.False(stopped.CanStop);

        Assert.Equal(MediaPlaybackState.Changing, MediaControlsState.From(Snapshot(PlayerStatus.Loading)).State);
    }

    [Fact]
    public void State_WithoutTags_UsesFileName() =>
        Assert.Equal("Druga", MediaControlsState.From(Snapshot(PlayerStatus.Playing, Other)).Title);

    [Fact]
    public void Timeline_FromSnapshot()
    {
        Assert.Null(MediaTimeline.From(Snapshot(PlayerStatus.Stopped, noTrack: true)));
        Assert.Null(MediaTimeline.From(Snapshot(PlayerStatus.Playing, Other)));
        Assert.Equal(
            new MediaTimeline(TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(4), CanSeek: true),
            MediaTimeline.From(Snapshot(PlayerStatus.Playing, position: TimeSpan.FromSeconds(30))));
        Assert.Equal(TimeSpan.FromMinutes(4), MediaTimeline.From(Snapshot(PlayerStatus.Playing, position: TimeSpan.FromMinutes(9)))!.Position);
    }

    [Fact]
    public void Start_ShowsCurrentState()
    {
        var player = new RecordingPlayer(Snapshot(PlayerStatus.Playing, position: TimeSpan.FromSeconds(10)));
        var display = new FakeDisplay();

        using var bridge = new MediaControlsBridge(player, display, _time);

        Assert.Equal(MediaPlaybackState.Playing, Assert.Single(display.States).State);
        Assert.Equal(TimeSpan.FromSeconds(10), Assert.Single(display.Timelines)!.Position);
    }

    [Fact]
    public void UnchangedState_IsNotSentAgain_PlayingPositionMovesOnItsOwn()
    {
        var player = new RecordingPlayer(Snapshot(PlayerStatus.Playing, position: TimeSpan.FromSeconds(10)));
        var display = new FakeDisplay();
        using var bridge = new MediaControlsBridge(player, display, _time);

        // Pesma svira dalje: pozicija raste zajedno sa vremenom, pa Windows ne dobija ništa novo.
        _time.Advance(TimeSpan.FromSeconds(20));
        player.SetSnapshot(Snapshot(PlayerStatus.Playing, position: TimeSpan.FromSeconds(30.5)));

        Assert.Single(display.States);
        Assert.Single(display.Timelines);
    }

    [Fact]
    public void Seek_SendsTimeline()
    {
        var player = new RecordingPlayer(Snapshot(PlayerStatus.Playing, position: TimeSpan.FromSeconds(10)));
        var display = new FakeDisplay();
        using var bridge = new MediaControlsBridge(player, display, _time);

        _time.Advance(TimeSpan.FromSeconds(1));
        player.SetSnapshot(Snapshot(PlayerStatus.Playing, position: TimeSpan.FromMinutes(2)));

        Assert.Single(display.States);
        Assert.Equal(2, display.Timelines.Count);
        Assert.Equal(TimeSpan.FromMinutes(2), display.Timelines[^1]!.Position);
    }

    [Fact]
    public void Pause_SendsStateAndTimeline_PausedPositionIsNotExpectedToMove()
    {
        var player = new RecordingPlayer(Snapshot(PlayerStatus.Playing, position: TimeSpan.FromSeconds(10)));
        var display = new FakeDisplay();
        using var bridge = new MediaControlsBridge(player, display, _time);

        player.SetSnapshot(Snapshot(PlayerStatus.Paused, position: TimeSpan.FromSeconds(10)));
        _time.Advance(TimeSpan.FromMinutes(1));
        player.SetSnapshot(Snapshot(PlayerStatus.Paused, position: TimeSpan.FromSeconds(10)));

        Assert.Equal([MediaPlaybackState.Playing, MediaPlaybackState.Paused], display.States.Select(state => state.State));
        Assert.Equal(2, display.Timelines.Count);
    }

    [Fact]
    public void NewTrack_And_ClearAll_AreShown()
    {
        var player = new RecordingPlayer(Snapshot(PlayerStatus.Playing));
        var display = new FakeDisplay();
        using var bridge = new MediaControlsBridge(player, display, _time);

        player.SetSnapshot(Snapshot(PlayerStatus.Playing, Other));
        player.SetSnapshot(Snapshot(PlayerStatus.Stopped, noTrack: true));

        Assert.Equal(["Ćaletova pesma", "Druga", string.Empty], display.States.Select(state => state.Title));
        Assert.Equal(MediaPlaybackState.Closed, display.States[^1].State);
        Assert.Null(display.Timelines[^1]);
    }

    [Theory]
    [InlineData(MediaControlButton.Play, "Play")]
    [InlineData(MediaControlButton.Pause, "Pause")]
    [InlineData(MediaControlButton.Stop, "Stop")]
    [InlineData(MediaControlButton.Next, "Next")]
    [InlineData(MediaControlButton.Previous, "Previous")]
    public void Buttons_BecomePlayerCommands(MediaControlButton button, string command)
    {
        var player = new RecordingPlayer(Snapshot(PlayerStatus.Playing));
        var display = new FakeDisplay();
        using var bridge = new MediaControlsBridge(player, display, _time);

        display.Press(button);

        Assert.Equal([command], player.Commands);
    }

    [Fact]
    public void SeekRequest_SeeksOnlyWhenPossible()
    {
        var player = new RecordingPlayer(Snapshot(PlayerStatus.Playing));
        var display = new FakeDisplay();
        using var bridge = new MediaControlsBridge(player, display, _time);

        display.RequestSeek(TimeSpan.FromSeconds(90));
        player.SetSnapshot(Snapshot(PlayerStatus.Playing) with { CanSeek = false });
        display.RequestSeek(TimeSpan.FromSeconds(20));

        Assert.Equal(["Seek " + TimeSpan.FromSeconds(90)], player.Commands);
    }

    [Fact]
    public void Dispose_StopsListening()
    {
        var player = new RecordingPlayer(Snapshot(PlayerStatus.Playing));
        var display = new FakeDisplay();
        var bridge = new MediaControlsBridge(player, display, _time);

        bridge.Dispose();
        player.SetSnapshot(Snapshot(PlayerStatus.Paused));
        display.Press(MediaControlButton.Next);

        Assert.Single(display.States);
        Assert.Empty(player.Commands);
        Assert.Equal(0, player.StateChangedSubscribers);
        Assert.False(display.HasListeners);
    }

    private static PlayerSnapshot Snapshot(PlayerStatus status, Track? track = null, TimeSpan position = default, bool noTrack = false) =>
        new()
        {
            Status = status,
            Track = noTrack ? null : track ?? Song,
            Position = position,
            Duration = (noTrack ? null : track ?? Song)?.Duration,
            CanSeek = true,
            Queue = PlayQueue.Empty,
            Playlists = PlaylistSet.Empty,
            Transition = new TransitionSnapshot(TimeSpan.Zero, TimeSpan.FromHours(1), IsPaused: false, IsRunning: false, []),
        };

    private sealed class FakeDisplay : IMediaControlsDisplay
    {
        public event EventHandler<MediaControlButtonEventArgs>? ButtonPressed;

        public event EventHandler<MediaSeekRequestedEventArgs>? SeekRequested;

        public List<MediaControlsState> States { get; } = [];

        public List<MediaTimeline?> Timelines { get; } = [];

        public bool HasListeners => ButtonPressed is not null || SeekRequested is not null;

        public void Show(MediaControlsState state) => States.Add(state);

        public void ShowTimeline(MediaTimeline? timeline) => Timelines.Add(timeline);

        public void Press(MediaControlButton button) => ButtonPressed?.Invoke(this, new MediaControlButtonEventArgs(button));

        public void RequestSeek(TimeSpan position) => SeekRequested?.Invoke(this, new MediaSeekRequestedEventArgs(position));
    }
}
