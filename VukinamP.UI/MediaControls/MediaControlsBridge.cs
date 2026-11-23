using VukinamP.Playback.Player;

namespace VukinamP.UI.MediaControls;

/// <summary>
/// Povezuje plejer sa Windows medijskim kontrolama: stanje, naslov i položaj iz <see cref="IPlayer.Snapshot"/> idu
/// prikazu Windowsa, a medijski tasteri (i na slušalicama) i dugmad iz prikaza postaju komande plejeru. Zato tasteri
/// rade i kad prozor plejera nije u fokusu.
/// </summary>
/// <remarks>
/// <para>
/// Prikaz se osvežava na <see cref="IPlayer.StateChanged"/> (pesma, Play/Pause, premotavanje, metapodaci), i to samo
/// kad se nešto promenilo. Položaj se ne šalje stalno: Windows ga sam pomera dok pesma svira, pa se šalje kad se
/// promeni pesma ili stanje, i kad pozicija odstupi od očekivane više od <see cref="PositionTolerance"/> (premotavanje).
/// </para>
/// <para>
/// Osvežavanje radi na niti koja je napravila most (UI nit, gde stiže i <see cref="IPlayer.StateChanged"/>). Tasteri
/// mogu da stignu sa bilo koje niti; komande plejera su bezbedne sa svake niti.
/// </para>
/// </remarks>
public sealed class MediaControlsBridge : IDisposable
{
    /// <summary>Odstupanje pozicije od očekivane posle kog se položaj ponovo šalje Windowsu.</summary>
    public static readonly TimeSpan PositionTolerance = TimeSpan.FromSeconds(2);

    private readonly IPlayer _player;
    private readonly IMediaControlsDisplay _display;
    private readonly TimeProvider _timeProvider;

    private MediaControlsState? _shownState;
    private MediaTimeline? _shownTimeline;
    private long _timelineShownAt;
    private bool _isDisposed;

    public MediaControlsBridge(IPlayer player, IMediaControlsDisplay display, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(display);

        _player = player;
        _display = display;
        _timeProvider = timeProvider ?? TimeProvider.System;

        _player.StateChanged += OnPlayerStateChanged;
        _display.ButtonPressed += OnButtonPressed;
        _display.SeekRequested += OnSeekRequested;
        Refresh();
    }

    /// <summary>Šalje Windowsu ono što se promenilo od poslednjeg slanja.</summary>
    public void Refresh()
    {
        if (_isDisposed)
        {
            return;
        }

        var snapshot = _player.Snapshot;
        var state = MediaControlsState.From(snapshot);
        var stateChanged = state != _shownState;
        if (stateChanged)
        {
            _display.Show(state);
        }

        var timeline = MediaTimeline.From(snapshot);
        if (stateChanged || NeedsTimelineUpdate(timeline, state.State))
        {
            _display.ShowTimeline(timeline);
            _shownTimeline = timeline;
            _timelineShownAt = _timeProvider.GetTimestamp();
        }

        _shownState = state;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _player.StateChanged -= OnPlayerStateChanged;
        _display.ButtonPressed -= OnButtonPressed;
        _display.SeekRequested -= OnSeekRequested;
    }

    private bool NeedsTimelineUpdate(MediaTimeline? timeline, MediaPlaybackState state)
    {
        if (timeline is null || _shownTimeline is null)
        {
            return timeline != _shownTimeline;
        }

        if (timeline.Duration != _shownTimeline.Duration || timeline.CanSeek != _shownTimeline.CanSeek)
        {
            return true;
        }

        // Windows pomera poziciju sam dok pesma svira; šalje se samo skok (premotavanje).
        var expected = _shownTimeline.Position;
        if (state == MediaPlaybackState.Playing)
        {
            expected += _timeProvider.GetElapsedTime(_timelineShownAt);
        }

        if (expected > timeline.Duration)
        {
            expected = timeline.Duration;
        }

        return (timeline.Position - expected).Duration() > PositionTolerance;
    }

    private void OnPlayerStateChanged(object? sender, EventArgs e) => Refresh();

    private void OnButtonPressed(object? sender, MediaControlButtonEventArgs e)
    {
        if (_isDisposed)
        {
            return;
        }

        switch (e.Button)
        {
            case MediaControlButton.Play:
                _player.Play();
                break;
            case MediaControlButton.Pause:
                _player.Pause();
                break;
            case MediaControlButton.Stop:
                _player.Stop();
                break;
            case MediaControlButton.Next:
                _player.Next();
                break;
            case MediaControlButton.Previous:
                _player.Previous();
                break;
        }
    }

    private void OnSeekRequested(object? sender, MediaSeekRequestedEventArgs e)
    {
        if (!_isDisposed && _player.Snapshot.CanSeek && e.Position >= TimeSpan.Zero)
        {
            _player.Seek(e.Position);
        }
    }
}
