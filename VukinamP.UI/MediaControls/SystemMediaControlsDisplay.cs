using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using WinMedia = global::Windows.Media;

namespace VukinamP.UI.MediaControls;

/// <summary>
/// Windows medijske kontrole (System Media Transport Controls) vezane za glavni prozor: Windows im šalje medijske
/// tastere i tastere na slušalicama i kad prozor nije u fokusu, a naslov i izvođač se vide u overlay-u glasnoće, u
/// medijskom prikazu Windowsa 11 i na zaključanom ekranu.
/// </summary>
/// <remarks>
/// Desktop program ih dobija za svoj prozor (<c>ISystemMediaTransportControlsInterop.GetForWindow</c>), preko WinRT
/// projekcije. Greška Windowsa pri osvežavanju ide u log i ne ruši plejer (kontrole su dodatak, ne osnovna funkcija).
/// </remarks>
public sealed partial class SystemMediaControlsDisplay : IMediaControlsDisplay, IDisposable
{
    private readonly WinMedia.SystemMediaTransportControls _controls;
    private readonly ILogger _logger;
    private string? _title;
    private string? _artist;
    private bool _isDisposed;

    private SystemMediaControlsDisplay(WinMedia.SystemMediaTransportControls controls, ILogger logger)
    {
        _controls = controls;
        _logger = logger;

        _controls.IsEnabled = true;
        _controls.IsPlayEnabled = true;
        _controls.ButtonPressed += OnButtonPressed;
        _controls.PlaybackPositionChangeRequested += OnPlaybackPositionChangeRequested;
    }

    public event EventHandler<MediaControlButtonEventArgs>? ButtonPressed;

    public event EventHandler<MediaSeekRequestedEventArgs>? SeekRequested;

    /// <summary>
    /// Kontrole za prozor <paramref name="window"/> (glavni prozor; poziva se sa njegove niti). Vraća null kad Windows
    /// ne može da ih da (stariji sistem, servis ne radi); razlog ide u log, a plejer radi bez njih.
    /// </summary>
    public static SystemMediaControlsDisplay? TryCreate(nint window, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        try
        {
            return new SystemMediaControlsDisplay(WinMedia.SystemMediaTransportControlsInterop.GetForWindow(window), logger);
        }
#pragma warning disable CA1031 // Medijske kontrole su dodatak: bilo koja greška Windowsa znači samo da ih nema.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogUnavailable(logger, exception);
            return null;
        }
    }

    public void Show(MediaControlsState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        Run(() =>
        {
            _controls.PlaybackStatus = ToStatus(state.State);
            _controls.IsPlayEnabled = true;
            _controls.IsPauseEnabled = state.CanPause;
            _controls.IsStopEnabled = state.CanStop;
            _controls.IsNextEnabled = state.CanNext;
            _controls.IsPreviousEnabled = state.CanPrevious;
            ShowMetadata(state);
        });
    }

    public void ShowTimeline(MediaTimeline? timeline) =>
        Run(() =>
        {
            var duration = timeline?.Duration ?? TimeSpan.Zero;
            _controls.UpdateTimelineProperties(new WinMedia.SystemMediaTransportControlsTimelineProperties
            {
                StartTime = TimeSpan.Zero,
                MinSeekTime = TimeSpan.Zero,
                Position = timeline?.Position ?? TimeSpan.Zero,
                MaxSeekTime = timeline is { CanSeek: true } ? duration : TimeSpan.Zero,
                EndTime = duration,
            });
        });

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _controls.ButtonPressed -= OnButtonPressed;
        _controls.PlaybackPositionChangeRequested -= OnPlaybackPositionChangeRequested;

        // Prikaz Windowsa ne sme da ostane sa pesmom programa koji je zatvoren.
        RunUnchecked(() =>
        {
            _controls.PlaybackStatus = WinMedia.MediaPlaybackStatus.Closed;
            _controls.DisplayUpdater.ClearAll();
            _controls.DisplayUpdater.Update();
            _controls.IsEnabled = false;
        });
    }

    private static WinMedia.MediaPlaybackStatus ToStatus(MediaPlaybackState state) => state switch
    {
        MediaPlaybackState.Stopped => WinMedia.MediaPlaybackStatus.Stopped,
        MediaPlaybackState.Changing => WinMedia.MediaPlaybackStatus.Changing,
        MediaPlaybackState.Playing => WinMedia.MediaPlaybackStatus.Playing,
        MediaPlaybackState.Paused => WinMedia.MediaPlaybackStatus.Paused,
        _ => WinMedia.MediaPlaybackStatus.Closed,
    };

    private static MediaControlButton? ToButton(WinMedia.SystemMediaTransportControlsButton button) => button switch
    {
        WinMedia.SystemMediaTransportControlsButton.Play => MediaControlButton.Play,
        WinMedia.SystemMediaTransportControlsButton.Pause => MediaControlButton.Pause,
        WinMedia.SystemMediaTransportControlsButton.Stop => MediaControlButton.Stop,
        WinMedia.SystemMediaTransportControlsButton.Next => MediaControlButton.Next,
        WinMedia.SystemMediaTransportControlsButton.Previous => MediaControlButton.Previous,
        _ => null,
    };

    // Naslov i izvođač se šalju samo kad se promene (nova pesma, stigli metapodaci), da prikaz ne treperi.
    private void ShowMetadata(MediaControlsState state)
    {
        var updater = _controls.DisplayUpdater;
        if (state.State == MediaPlaybackState.Closed)
        {
            if (_title is not null)
            {
                updater.ClearAll();
                updater.Update();
                _title = null;
                _artist = null;
            }

            return;
        }

        if (string.Equals(state.Title, _title, StringComparison.Ordinal) && string.Equals(state.Artist, _artist, StringComparison.Ordinal))
        {
            return;
        }

        updater.Type = WinMedia.MediaPlaybackType.Music;
        updater.MusicProperties.Title = state.Title;
        updater.MusicProperties.Artist = state.Artist;
        updater.Update();
        _title = state.Title;
        _artist = state.Artist;
    }

    private void Run(Action action)
    {
        if (!_isDisposed)
        {
            RunUnchecked(action);
        }
    }

    private void RunUnchecked(Action action)
    {
        try
        {
            action();
        }
        catch (COMException exception)
        {
            LogUpdateFailed(_logger, exception);
        }
    }

    private void OnButtonPressed(WinMedia.SystemMediaTransportControls sender, WinMedia.SystemMediaTransportControlsButtonPressedEventArgs args)
    {
        if (ToButton(args.Button) is { } button)
        {
            ButtonPressed?.Invoke(this, new MediaControlButtonEventArgs(button));
        }
    }

    private void OnPlaybackPositionChangeRequested(WinMedia.SystemMediaTransportControls sender, WinMedia.PlaybackPositionChangeRequestedEventArgs args) =>
        SeekRequested?.Invoke(this, new MediaSeekRequestedEventArgs(args.RequestedPlaybackPosition));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Windows medijske kontrole nisu dostupne; medijski tasteri i naslov u prikazu Windowsa neće raditi.")]
    private static partial void LogUnavailable(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Windows medijske kontrole nisu prihvatile novo stanje.")]
    private static partial void LogUpdateFailed(ILogger logger, Exception exception);
}
