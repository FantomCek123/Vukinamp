using System.Diagnostics;
using System.Drawing;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using VuknamP.Core.Media;
using VuknamP.Core.Settings;
using VuknamP.Core.Tracks;
using VuknamP.Infrastructure.Settings;
using VuknamP.Playback.Player;
using VuknamP.Playback.Playlists;
using VuknamP.Playback.Queueing;
using VuknamP.Tests.Settings;
using VuknamP.Tests.Video;
using VuknamP.UI.Shortcuts;
using VuknamP.UI.VideoWindow;
using VuknamP.Video.Decoding;
using VuknamP.Video.Settings;
using Forms = System.Windows.Forms;

namespace VuknamP.Tests.UI.VideoWindow;

public sealed class VideoPresenterTests
{
    private const int OffScreen = -20000;
    private static readonly TimeSpan FrameDuration = TimeSpan.FromMilliseconds(40);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private static readonly Track VideoTrack = new(LocalFileLocation.FromPath(@"C:\Muzika\Spot.mp4")) { Artist = "Izvođač", Title = "Spot" };
    private static readonly Track AudioTrack = new(LocalFileLocation.FromPath(@"C:\Muzika\Pesma.mp3")) { Artist = "Izvođač", Title = "Pesma" };

    [Fact]
    public void TrackWithVideo_OpensWindow_AndShowsFrameForHeardSound()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));

            WaitUntil(() => scope.Form.Visible && scope.Form.Frame is not null && scope.Form.Frame.Timestamp == TimeSpan.FromSeconds(1));

            // Pozicija 1,105 s, kašnjenje izlaza 105 ms: čuje se 1,0 s, pa je to i slika.
            Assert.Equal(@"C:\Muzika\Spot.mp4", Assert.Single(scope.Sources.Opened));
            Assert.Equal(25, FakeVideoSource.IndexOf(scope.Form.Frame!));
        });
    }

    [Fact]
    public void AudioDelay_MovesPicture()
    {
        RunOnSta(scope =>
        {
            scope.Settings.Set(AudioDelaySetting.Instance, 200);
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));

            WaitUntil(() => scope.Form.Frame is { } frame && frame.Timestamp == TimeSpan.FromMilliseconds(1200));
        });
    }

    [Fact]
    public void TrackWithoutVideo_ShowsTrackName_AndDoesNotOpenWindow()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(AudioTrack, PlayerStatus.Playing, TimeSpan.Zero));

            WaitUntil(() => scope.Sources.Opened.Count == 1 && scope.Form.TrackName == "Izvođač - Pesma");
            Pump(TimeSpan.FromMilliseconds(300));

            Assert.False(scope.Form.Visible);
            Assert.Null(scope.Form.Frame);
            Assert.Null(scope.Presenter.Decoder);
        });
    }

    [Fact]
    public void ClosedWindow_StaysClosedForSameTrack_AndOpensForNextVideo()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);

            scope.Form.Close();
            Pump(TimeSpan.FromMilliseconds(400));
            Assert.False(scope.Form.Visible);
            Assert.Null(scope.Presenter.Decoder);
            Assert.Single(scope.Sources.Opened);

            var next = new Track(LocalFileLocation.FromPath(@"C:\Muzika\Drugi spot.mp4"));
            scope.Player.SetSnapshot(Snapshot(next, PlayerStatus.Playing, TimeSpan.Zero));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);
            Assert.Equal(2, scope.Sources.Opened.Count);
        });
    }

    [Fact]
    public void ToggleWindow_HidesAndReopensCurrentVideo()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);

            scope.Presenter.ToggleWindow();
            Assert.False(scope.Form.Visible);
            Assert.Null(scope.Presenter.Decoder);

            scope.Presenter.ToggleWindow();
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);
            Assert.Equal(2, scope.Sources.Opened.Count);
        });
    }

    [Fact]
    public void Stop_ClosesDecoder_AndShowsTrackName()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Frame is not null);

            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Stopped, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Presenter.Decoder is null && scope.Form.Frame is null);

            Assert.Equal("Izvođač - Spot", scope.Form.TrackName);
        });
    }

    [Fact]
    public void VideoOff_DoesNotOpenAnything()
    {
        RunOnSta(scope =>
        {
            scope.Settings.Set(ShowVideoSetting.Instance, VideoDisplayMode.Never);
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            Pump(TimeSpan.FromMilliseconds(400));

            Assert.Empty(scope.Sources.Opened);
            Assert.False(scope.Form.Visible);
        });
    }

    [Fact]
    public void StepAudioDelay_ChangesSettingByStep()
    {
        RunOnSta(scope =>
        {
            scope.Settings.Set(AudioDelayStepSetting.Instance, 100);

            Assert.Equal("Audio delay: +100 ms", scope.Presenter.StepAudioDelay(1));
            Assert.Equal("Audio delay: +200 ms", scope.Presenter.StepAudioDelay(1));
            Assert.Equal("Audio delay: +100 ms", scope.Presenter.StepAudioDelay(-1));
            Assert.Equal("Audio delay: 0 ms", scope.Presenter.StepAudioDelay(0));
            Assert.Equal(0, scope.Settings.GetValue(AudioDelaySetting.Instance));
        });
    }

    [Fact]
    public void VideoForm_PaintsFrameWithBars()
    {
        RunOnSta(scope =>
        {
            scope.Form.Location = new Point(OffScreen, OffScreen);
            scope.Form.ClientSize = new Size(400, 400);
            var pixels = new byte[4 * 2 * 4];
            for (var offset = 0; offset < pixels.Length; offset += 4)
            {
                pixels[offset + 2] = 255; // crvena (BGRX)
            }

            scope.Form.ShowFrame(new VuknamP.Video.Frames.VideoFrame(pixels, 4, 2, TimeSpan.Zero, FrameDuration), 2.0);
            scope.Form.Show();
            Forms.Application.DoEvents();

            using var bitmap = new Bitmap(scope.Form.Width, scope.Form.Height);
            scope.Form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, scope.Form.Size));
            var client = scope.Form.RectangleToScreen(scope.Form.ClientRectangle);
            var offsetX = client.Left - scope.Form.Left;
            var offsetY = client.Top - scope.Form.Top;

            // Slika 2:1 u kvadratu: crvena u sredini, crne trake gore i dole.
            Assert.Equal(Color.FromArgb(255, 0, 0).ToArgb(), bitmap.GetPixel(offsetX + 200, offsetY + 200).ToArgb());
            Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(offsetX + 200, offsetY + 20).ToArgb());
            Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(offsetX + 200, offsetY + 380).ToArgb());
        });
    }

    [Fact]
    public void VideoForm_ForwardsShortcutsToMainWindow()
    {
        var actions = new List<ShortcutAction>();
        RunOnSta(_ =>
        {
            using var form = new VideoForm(action =>
            {
                actions.Add(action);
                return action != ShortcutAction.None;
            });

            Assert.Equal(ShortcutAction.ToggleVideoWindow, ShortcutCatalog.Find(Forms.Keys.Alt | Forms.Keys.V, ShortcutScope.VideoWindow));
            Assert.Equal(ShortcutAction.Play, ShortcutCatalog.Find(Forms.Keys.X, ShortcutScope.VideoWindow));
        });
    }

    private static PlayerSnapshot Snapshot(Track track, PlayerStatus status, TimeSpan position) => new()
    {
        Status = status,
        Track = track,
        Position = position,
        OutputLatency = TimeSpan.FromMilliseconds(105),
        Queue = PlayQueue.Empty,
        Playlists = PlaylistSet.Empty,
        Transition = new TransitionSnapshot(TimeSpan.Zero, TimeSpan.FromHours(1), IsPaused: false, IsRunning: false, []),
    };

    private static void WaitUntil(Func<bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed > WaitTimeout)
            {
                throw new TimeoutException("Uslov nije ispunjen.");
            }

            Forms.Application.DoEvents();
            Thread.Sleep(5);
        }
    }

    private static void Pump(TimeSpan duration)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < duration)
        {
            Forms.Application.DoEvents();
            Thread.Sleep(5);
        }
    }

    private static void RunOnSta(Action<Scope> action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Forms.Application.SetUnhandledExceptionMode(Forms.UnhandledExceptionMode.ThrowException, threadScope: true);
                SynchronizationContext.SetSynchronizationContext(new Forms.WindowsFormsSynchronizationContext());
                using var scope = new Scope();
                action(scope);
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private sealed class Scope : IDisposable
    {
        private readonly SettingsService _settings = new(new SettingsCatalog(VideoSettings.All), new FakeSettingsStore(), new FakeTimeProvider());
        private readonly Forms.Form _owner = new() { StartPosition = Forms.FormStartPosition.Manual, Location = new Point(OffScreen, OffScreen), ShowInTaskbar = false };

        public Scope()
        {
            Player = new RecordingPlayer(Snapshot(AudioTrack, PlayerStatus.Stopped, TimeSpan.Zero) with { Track = null });
            Form = new VideoForm(_ => false);
            _owner.Show();
            Presenter = new VideoPresenter(Player, _settings, Form, _owner, new VideoServices(Sources, NullLoggerFactory.Instance));
        }

        public RecordingPlayer Player { get; }

        public SettingsService Settings => _settings;

        public FakeVideoFactory Sources { get; } = new();

        public VideoForm Form { get; }

        public VideoPresenter Presenter { get; }

        public void Dispose()
        {
            Presenter.Dispose();
            Form.Dispose();
            _owner.Dispose();
            _settings.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    // .mp4 ima sliku (lažni izvor od 100 s), ostalo samo zvuk.
    private sealed class FakeVideoFactory : IVideoSourceFactory
    {
        private readonly Lock _gate = new();
        private readonly List<string> _opened = [];

        public IReadOnlyList<string> Opened
        {
            get
            {
                lock (_gate)
                {
                    return [.. _opened];
                }
            }
        }

        public IVideoFrameSource? TryOpen(string path, VideoSourceOptions options)
        {
            lock (_gate)
            {
                _opened.Add(path);
            }

            return path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ? new FakeVideoSource(2500, FrameDuration) : null;
        }
    }
}
