using System.Diagnostics;
using System.Drawing;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Core.Media;
using VukinamP.Core.Settings;
using VukinamP.Core.Tracks;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.Playback.Settings;
using VukinamP.Sources.Subtitles;
using VukinamP.Tests.Infrastructure;
using VukinamP.Tests.Settings;
using VukinamP.Tests.Video;
using VukinamP.UI.Settings;
using VukinamP.UI.Shortcuts;
using VukinamP.UI.Skins;
using VukinamP.UI.VideoWindow;
using VukinamP.Video.Decoding;
using VukinamP.Video.Settings;
using Forms = System.Windows.Forms;

namespace VukinamP.Tests.UI.VideoWindow;

public sealed partial class VideoPresenterTests
{
    private const int OffScreen = -20000;
    private const int WmKeyDown = 0x0100;
    private static readonly TimeSpan FrameDuration = TimeSpan.FromMilliseconds(40);
    private static readonly TimeSpan VideoLength = TimeSpan.FromSeconds(100);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private static readonly Track VideoTrack = new(LocalFileLocation.FromPath(@"C:\Muzika\Spot.mp4")) { Artist = "Izvođač", Title = "Spot" };
    private static readonly Track NextVideoTrack = new(LocalFileLocation.FromPath(@"C:\Muzika\Drugi spot.mp4")) { Artist = "Izvođač", Title = "Drugi spot" };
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
            Assert.Equal("fake, 4×2, 25 fps", scope.Form.InfoText);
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
    public void ClosedWindow_StaysOffForNextVideos_UntilTurnedOnAgain()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);

            scope.Form.Close();
            Pump(TimeSpan.FromMilliseconds(400));
            Assert.False(scope.Form.Visible);
            Assert.True(scope.Presenter.IsClosedByUser);
            Assert.Null(scope.Presenter.Decoder);
            Assert.Single(scope.Sources.Opened);

            // Sledeći spot se pušta samo kao zvuk: prozor se ne otvara sam, slika se ni ne otvara.
            scope.Player.SetSnapshot(Snapshot(NextVideoTrack, PlayerStatus.Playing, TimeSpan.Zero));
            Pump(TimeSpan.FromMilliseconds(400));
            Assert.False(scope.Form.Visible);
            Assert.Single(scope.Sources.Opened);

            // Alt+V (ili meni) ga ponovo uključuje.
            scope.Presenter.ToggleWindow();
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);
            Assert.False(scope.Presenter.IsClosedByUser);
            Assert.Equal(2, scope.Sources.Opened.Count);
        });
    }

    [Fact]
    public void TurnedOffInLastSession_DoesNotOpenByItself()
    {
        RunOnSta(scope =>
        {
            scope.Presenter.IsClosedByUser = true;
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            Pump(TimeSpan.FromMilliseconds(400));

            Assert.False(scope.Form.Visible);
            Assert.Empty(scope.Sources.Opened);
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
            Assert.Equal(string.Empty, scope.Form.InfoText);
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
    public void StepAudioDelay_ChangesSettingByStep_AndShowsItOnPicture()
    {
        RunOnSta(scope =>
        {
            scope.Settings.Set(AudioDelayStepSetting.Instance, 100);
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);

            Assert.Equal("Audio delay: +100 ms", scope.Presenter.StepAudioDelay(1));
            Assert.Equal("Audio delay: +200 ms", scope.Presenter.StepAudioDelay(1));
            Assert.Equal("Audio delay: +100 ms", scope.Presenter.StepAudioDelay(-1));
            Assert.Equal("Audio delay: +100 ms", scope.Form.OsdMessage);
            Assert.Equal("Audio delay: 0 ms", scope.Presenter.StepAudioDelay(0));
            Assert.Equal(0, scope.Settings.GetValue(AudioDelaySetting.Instance));
        });
    }

    [Fact]
    public void TrackTitle_IsShownOnPicture_WhenTrackStarts()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));

            WaitUntil(() => scope.Form.Visible && scope.Form.OsdMessage == "Izvođač - Spot");
        });
    }

    [Fact]
    public void TrackTitle_Off_NothingOnPicture()
    {
        RunOnSta(scope =>
        {
            scope.Settings.Set(ShowTrackTitleSetting.Instance, false);
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Form.Frame is not null);
            Pump(TimeSpan.FromMilliseconds(100));

            Assert.Null(scope.Form.OsdMessage);
        });
    }

    [Fact]
    public void CycleAspectRatio_RemembersSetting_AndShowsNotice()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);

            scope.Presenter.CycleAspectRatio();
            Assert.Equal(VideoAspectRatio.Wide, scope.Settings.GetVideoAspectRatio());
            Assert.Equal("Aspect ratio: 16:9", scope.Form.OsdMessage);

            scope.Presenter.SetAspectRatio(VideoAspectRatio.Stretch);
            Assert.Equal("Aspect ratio: Stretch", scope.Form.OsdMessage);

            scope.Presenter.Menu.UpdateItems();
            var aspect = scope.Presenter.Menu.Items.OfType<Forms.ToolStripMenuItem>().Single(item => item.Text!.StartsWith("Aspect ratio", StringComparison.Ordinal));
            var checkedItem = Assert.Single(aspect.DropDownItems.OfType<Forms.ToolStripMenuItem>(), item => item.Checked);
            Assert.Equal("Stretch", checkedItem.Text);
        });
    }

    [Fact]
    public void Menu_HasVideoOptions_NoSizes_ShortcutsInOwnColumn()
    {
        var opened = 0;
        RunOnSta(
            scope =>
            {
                scope.Presenter.Menu.UpdateItems();
                var items = scope.Presenter.Menu.Items.OfType<Forms.ToolStripMenuItem>().ToList();
                Assert.DoesNotContain(items, item => item.Text!.Contains("size", StringComparison.OrdinalIgnoreCase));

                var fullscreen = items.Single(item => item.Text == "Fullscreen");
                Assert.Equal("Alt+Enter", fullscreen.ShortcutKeyDisplayString);
                Assert.Equal("Ctrl+A", items.Single(item => item.Text == "Always on top").ShortcutKeyDisplayString);

                items.Single(item => item.Text == "Video options…").PerformClick();
                Assert.Equal(1, opened);
            },
            openOptions: () => opened++);
    }

    [Fact]
    public void AlwaysOnTop_FollowsSetting()
    {
        RunOnSta(scope =>
        {
            Assert.False(scope.Form.TopMost);

            // Jedno podešavanje za sve prozore programa.
            scope.Presenter.ToggleAlwaysOnTop();
            Assert.True(scope.Settings.GetValue(AlwaysOnTopSetting.Instance));
            Assert.True(scope.Form.TopMost);

            scope.Settings.Set(AlwaysOnTopSetting.Instance, false);
            Assert.False(scope.Form.TopMost);
        });
    }

    [Fact]
    public void Crossfade_OldPictureFadesOverNewOne()
    {
        RunOnSta(scope =>
        {
            // Stara pesma je 0,6 s pre kraja (crossfade 5 s), pa promena pesme znači prelaz od 0,6 s.
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, VideoLength - TimeSpan.FromMilliseconds(600)));
            WaitUntil(() => scope.Form.Visible && scope.Form.Frame is not null);

            scope.Player.SetSnapshot(Snapshot(NextVideoTrack, PlayerStatus.Playing, TimeSpan.Zero));
            WaitUntil(() => scope.Form.Overlay is not null && scope.Form.OverlayOpacity is > 0 and <= 1);

            WaitUntil(() => scope.Form.Overlay is null && scope.Presenter.Decoder is not null);
            Assert.Equal(2, scope.Sources.Opened.Count);
        });
    }

    [Fact]
    public void ManualTrackChange_MidTrack_HasNoCrossfade()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(10)));
            WaitUntil(() => scope.Form.Visible && scope.Form.Frame is not null);

            scope.Player.SetSnapshot(Snapshot(NextVideoTrack, PlayerStatus.Playing, TimeSpan.Zero));
            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed < TimeSpan.FromMilliseconds(300))
            {
                Assert.Null(scope.Form.Overlay);
                Forms.Application.DoEvents();
                Thread.Sleep(5);
            }
        });
    }

    [Fact]
    public void TakeSnapshot_SavesPng_AndShowsFileName()
    {
        using var directory = new TempDirectory();
        RunOnSta(scope =>
        {
            scope.Presenter.SnapshotFolder = directory.Combine("Pictures", "VukinamP");
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Form.Frame is not null);

            var task = scope.Presenter.TakeSnapshotAsync();
            WaitUntil(() => task.IsCompleted);

            var path = task.Result;
            Assert.NotNull(path);
            Assert.StartsWith("VukinamP ", Path.GetFileName(path), StringComparison.Ordinal);
            Assert.EndsWith(" Izvođač - Spot.png", path, StringComparison.Ordinal);
            using (var image = Image.FromFile(path))
            {
                Assert.Equal(new Size(4, 2), image.Size);
            }

            Assert.StartsWith("Snapshot saved: VukinamP ", scope.Form.OsdMessage, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void TakeSnapshot_WithoutPicture_SavesNothing()
    {
        RunOnSta(scope =>
        {
            var task = scope.Presenter.TakeSnapshotAsync();
            WaitUntil(() => task.IsCompleted);

            Assert.Null(task.Result);
        });
    }

    [Fact]
    public void Fullscreen_CoversScreen_AndRestoresWindow()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);
            var windowed = scope.Form.Bounds;

            scope.Presenter.ToggleFullscreen();
            Assert.True(scope.Form.IsFullscreen);
            Assert.True(scope.Presenter.IsFullscreen);
            Assert.Equal(Forms.Screen.FromControl(scope.Form).Bounds, scope.Form.Bounds);
            Assert.Equal(windowed, scope.Form.SavedBounds);
            Assert.True(scope.Form.IsControlBarShown);

            scope.Presenter.ExitFullscreen();
            Assert.False(scope.Form.IsFullscreen);
            Assert.Equal(windowed, scope.Form.Bounds);
            Assert.False(scope.Form.IsControlBarShown);
        });
    }

    [Fact]
    public void Fullscreen_ArrowsNextAndMute_GoToThePlayer()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);
            scope.Presenter.ToggleFullscreen();
            Assert.True(scope.Form.IsFullscreen);

            var keys = new[] { Forms.Keys.Left, Forms.Keys.Right, Forms.Keys.N, Forms.Keys.M, Forms.Keys.B, Forms.Keys.Up, Forms.Keys.Down };
            foreach (var key in keys)
            {
                var message = Forms.Message.Create(scope.Form.Handle, WmKeyDown, (nint)key, 0);
                scope.Form.PreProcessMessage(ref message);
            }

            scope.Presenter.ExitFullscreen();
            Assert.Equal(
                [
                    ShortcutAction.SeekBackward, ShortcutAction.SeekForward, ShortcutAction.Next, ShortcutAction.ToggleMute,
                    ShortcutAction.Previous, ShortcutAction.VolumeUp, ShortcutAction.VolumeDown,
                ],
                scope.Shortcuts);
        });
    }

    [Fact]
    public void HidingWindow_LeavesFullscreen()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);
            var windowed = scope.Form.Bounds;

            scope.Presenter.ToggleFullscreen();
            scope.Presenter.ToggleWindow();

            Assert.False(scope.Form.IsFullscreen);
            Assert.Equal(windowed, scope.Form.Bounds);
        });
    }

    [Fact]
    public void Window_HasOneSize_NextToMainWindow()
    {
        RunOnSta(scope =>
        {
            var dpi = scope.Form.DeviceDpi;
            var picture = new Size(480 * dpi / 96, 270 * dpi / 96);
            var expected = new Size(picture.Width, picture.Height + VideoWindowLayout.ChromeHeight);
            Assert.Equal(expected, scope.Form.WindowSize);
            Assert.Equal(expected, scope.Form.ClientSize);

            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);
            Assert.Equal(expected, scope.Form.ClientSize);
            Assert.False(scope.Form.IsFullscreen);

            // Ctrl+D uveća okvir, a prostor za sliku ostaje isti.
            scope.Form.Zoom = 2;
            Assert.Equal(new Size(picture.Width, picture.Height + (2 * VideoWindowLayout.ChromeHeight)), scope.Form.ClientSize);
        });
    }

    [Fact]
    public void StartSize_Fullscreen_EveryNewTrackGoesFullscreen()
    {
        RunOnSta(scope =>
        {
            scope.Settings.Set(VideoStartSizeSetting.Instance, VideoStartSize.Fullscreen);
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Form.IsFullscreen);

            scope.Presenter.ExitFullscreen();
            scope.Player.SetSnapshot(Snapshot(NextVideoTrack, PlayerStatus.Playing, TimeSpan.Zero));
            WaitUntil(() => scope.Form.IsFullscreen && scope.Sources.Opened.Count == 2);

            scope.Presenter.ExitFullscreen();
        });
    }

    [Fact]
    public void MinimizedWindow_StaysMinimizedForNextTrack_AltVRestoresIt()
    {
        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(VideoTrack, PlayerStatus.Playing, TimeSpan.FromSeconds(1)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);
            var windowed = scope.Form.Bounds;

            scope.Form.WindowState = Forms.FormWindowState.Minimized;
            Assert.True(scope.Form.IsMinimized);
            Assert.False(scope.Form.IsPictureVisible);
            Assert.Equal(windowed, scope.Form.SavedBounds);

            scope.Player.SetSnapshot(Snapshot(NextVideoTrack, PlayerStatus.Playing, TimeSpan.Zero));
            WaitUntil(() => scope.Sources.Opened.Count == 2 && scope.Presenter.Decoder is not null);
            Pump(TimeSpan.FromMilliseconds(100));
            Assert.True(scope.Form.IsMinimized);

            scope.Presenter.ToggleWindow();
            Assert.False(scope.Form.IsMinimized);
            Assert.True(scope.Form.Visible);
            WaitUntil(() => scope.Form.Frame is not null);
        });
    }

    [Fact]
    public void VideoForm_HasTaskbarButton_WithTrackTitle()
    {
        RunOnSta(scope =>
        {
            Assert.True(scope.Form.ShowInTaskbar);
            Assert.Equal("Video", scope.Form.Text);

            scope.Form.TrackName = "Izvođač - Spot";
            Assert.Equal("Izvođač - Spot - Video", scope.Form.Text);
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

            scope.Form.ShowFrame(new VukinamP.Video.Frames.VideoFrame(pixels, 4, 2, TimeSpan.Zero, FrameDuration), 2.0);
            scope.Form.Show();
            Forms.Application.DoEvents();

            using var bitmap = new Bitmap(scope.Form.Width, scope.Form.Height);
            scope.Form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, scope.Form.Size));

            // Slika 2:1 u prostoru 400×372 (ispod naslovne i iznad donje trake): crvena u sredini, crne trake gore i dole.
            Assert.Equal(Color.FromArgb(255, 0, 0).ToArgb(), bitmap.GetPixel(200, 200).ToArgb());
            Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(200, 30).ToArgb());
            Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(200, 370).ToArgb());
        });
    }

    [Fact]
    public void VideoForm_PaintsOverlayBlended()
    {
        RunOnSta(scope =>
        {
            scope.Form.Location = new Point(OffScreen, OffScreen);
            scope.Form.ClientSize = new Size(400, 400);
            scope.Form.ShowFrame(SolidFrame(blue: 255), 0);
            scope.Form.ShowOverlay(SolidFrame(red: 255), 0, 0.5);
            scope.Form.Show();
            Forms.Application.DoEvents();

            using var bitmap = new Bitmap(scope.Form.Width, scope.Form.Height);
            scope.Form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, scope.Form.Size));
            var pixel = bitmap.GetPixel(200, 200);

            // Pola crvene preko plave.
            Assert.InRange(pixel.R, 110, 145);
            Assert.InRange(pixel.B, 110, 145);
        });
    }

    [Fact]
    public void Shortcuts_ForVideoWindow()
    {
        Assert.Equal(ShortcutAction.ToggleVideoWindow, ShortcutCatalog.Find(Forms.Keys.Alt | Forms.Keys.V, ShortcutScope.VideoWindow));
        Assert.Equal(ShortcutAction.Play, ShortcutCatalog.Find(Forms.Keys.X, ShortcutScope.VideoWindow));
        Assert.Equal(ShortcutAction.ToggleFullscreen, ShortcutCatalog.Find(Forms.Keys.Alt | Forms.Keys.Enter, ShortcutScope.MainWindow));
        Assert.Equal(ShortcutAction.ToggleFullscreen, ShortcutCatalog.Find(Forms.Keys.Alt | Forms.Keys.Enter, ShortcutScope.VideoWindow));
        Assert.Equal(ShortcutAction.ExitFullscreen, ShortcutCatalog.Find(Forms.Keys.Escape, ShortcutScope.VideoWindow));
        Assert.Equal(ShortcutAction.None, ShortcutCatalog.Find(Forms.Keys.Escape, ShortcutScope.MainWindow));
        Assert.Equal(ShortcutAction.None, ShortcutCatalog.Find(Forms.Keys.Alt | Forms.Keys.D1, ShortcutScope.VideoWindow));
        Assert.Equal(ShortcutAction.Previous, ShortcutCatalog.Find(Forms.Keys.B, ShortcutScope.VideoWindow));
        Assert.Equal(ShortcutAction.Next, ShortcutCatalog.Find(Forms.Keys.N, ShortcutScope.MainWindow));
        Assert.Equal(ShortcutAction.None, ShortcutCatalog.Find(Forms.Keys.Z, ShortcutScope.MainWindow));
        Assert.Equal(ShortcutAction.CycleAspectRatio, ShortcutCatalog.Find(Forms.Keys.A, ShortcutScope.VideoWindow));
        Assert.Equal(ShortcutAction.TakeSnapshot, ShortcutCatalog.Find(Forms.Keys.Shift | Forms.Keys.S, ShortcutScope.VideoWindow));
        Assert.Equal(ShortcutAction.ToggleAlwaysOnTop, ShortcutCatalog.Find(Forms.Keys.Control | Forms.Keys.A, ShortcutScope.VideoWindow));
        Assert.Equal(ShortcutAction.ToggleAlwaysOnTop, ShortcutCatalog.Find(Forms.Keys.Control | Forms.Keys.A, ShortcutScope.MainWindow));
        Assert.Equal(ShortcutAction.None, ShortcutCatalog.Find(Forms.Keys.A, ShortcutScope.PlaylistEditor));
    }

    private static VukinamP.Video.Frames.VideoFrame SolidFrame(byte red = 0, byte blue = 0)
    {
        var pixels = new byte[4 * 2 * 4];
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            pixels[offset] = blue;
            pixels[offset + 2] = red;
        }

        return new VukinamP.Video.Frames.VideoFrame(pixels, 4, 2, TimeSpan.Zero, FrameDuration);
    }

    private static PlayerSnapshot Snapshot(Track track, PlayerStatus status, TimeSpan position) => new()
    {
        Status = status,
        Track = track,
        Position = position,
        Duration = VideoLength,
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

    private static void RunOnSta(Action<Scope> action, Action? openOptions = null, SubtitleSearchService? online = null)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Forms.Application.SetUnhandledExceptionMode(Forms.UnhandledExceptionMode.ThrowException, threadScope: true);
                SynchronizationContext.SetSynchronizationContext(new Forms.WindowsFormsSynchronizationContext());
                using var scope = new Scope(openOptions, online);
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
        private readonly SettingsService _settings = new(
            new SettingsCatalog([.. PlaybackSettings.All, .. VideoSettings.All, .. UiSettings.All]), new FakeSettingsStore(), new FakeTimeProvider());

        private readonly Forms.Form _owner = new() { StartPosition = Forms.FormStartPosition.Manual, Location = new Point(OffScreen, OffScreen), ShowInTaskbar = false };
        private readonly DefaultSkin _skin = new();

        public Scope(Action? openOptions, SubtitleSearchService? online)
        {
            Player = new RecordingPlayer(Snapshot(AudioTrack, PlayerStatus.Stopped, TimeSpan.Zero) with { Track = null });
            Form = new VideoForm(_skin, action =>
            {
                if (action != ShortcutAction.None)
                {
                    Shortcuts.Add(action);
                }

                return false;
            });
            _owner.Show();
            Presenter = new VideoPresenter(Player, _settings, Form, _owner, new VideoServices(Sources, NullLoggerFactory.Instance, online), openOptions);
        }

        public RecordingPlayer Player { get; }

        /// <summary>Prečice koje je prozor "Video" prosledio glavnom prozoru.</summary>
        public List<ShortcutAction> Shortcuts { get; } = [];

        public SettingsService Settings => _settings;

        public FakeVideoFactory Sources { get; } = new();

        public VideoForm Form { get; }

        public VideoPresenter Presenter { get; }

        public void Dispose()
        {
            Presenter.Dispose();
            Form.Dispose();
            _owner.Dispose();
            _skin.Dispose();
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
