using System.Drawing;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Time.Testing;
using VuknamP.Audio.Settings;
using VuknamP.Core.Settings;
using VuknamP.Infrastructure.Settings;
using VuknamP.Playback.Player;
using VuknamP.Playback.Playlists;
using VuknamP.Playback.Settings;
using VuknamP.Sources.Settings;
using VuknamP.Tests.Settings;
using VuknamP.UI.Settings;
using VuknamP.UI.Shortcuts;
using VuknamP.UI.Visualization;
using Forms = System.Windows.Forms;

namespace VuknamP.Tests.UI.Visualization;

public sealed class VisualizationFormTests
{
    private const int OffScreen = -20000;

    [Fact]
    public void Shortcut_IsCtrlShiftK_Everywhere()
    {
        Assert.Equal(ShortcutAction.ToggleVisualizationWindow, ShortcutCatalog.Find(Forms.Keys.Control | Forms.Keys.Shift | Forms.Keys.K, ShortcutScope.MainWindow));
        Assert.Equal(ShortcutAction.ToggleVisualizationWindow, ShortcutCatalog.Find(Forms.Keys.Control | Forms.Keys.Shift | Forms.Keys.K, ShortcutScope.PlaylistEditor));
        Assert.Equal(ShortcutAction.ToggleVisualizationWindow, ShortcutCatalog.Find(Forms.Keys.Control | Forms.Keys.Shift | Forms.Keys.K, ShortcutScope.VideoWindow));
    }

    [Fact]
    public void Quality_LimitsInternalWidth()
    {
        Assert.Equal(320, VisualizationForm.GetMaxInternalWidth(VisualizationQuality.Low));
        Assert.Equal(480, VisualizationForm.GetMaxInternalWidth(VisualizationQuality.Normal));
        Assert.Equal(640, VisualizationForm.GetMaxInternalWidth(VisualizationQuality.High));
        Assert.Contains(VisualizationQualitySetting.Instance, VisualizationSettings.All);
    }

    [Fact]
    public void Window_RendersSound_GoesFullscreenAndBack_AndCloseOnlyHides()
    {
        RunOnSta(() =>
        {
            var settings = CreateSettings();
            var player = CreatePlayer();
            player.Waveform = Enumerable.Range(0, 1000).Select(i => MathF.Sin(i / 10f) * 0.5f).ToArray();
            player.Spectrum = Enumerable.Repeat(0.5f, 19).ToArray();
            using var owner = new Forms.Form { StartPosition = Forms.FormStartPosition.Manual, Location = new Point(OffScreen, OffScreen) };
            owner.Show();
            using var form = new VisualizationForm(player, settings, _ => false);

            form.Open(owner);
            form.Location = new Point(OffScreen, OffScreen);
            form.ClientSize = new Size(1280, 720);
            form.RenderFrame();

            Assert.True(form.Visible);
            Assert.Equal(new Size(426, 240), form.InternalSize);
            var windowed = form.Bounds;

            form.ToggleFullscreen();
            Assert.True(form.IsFullscreen);
            Assert.Equal(Forms.Screen.FromControl(form).Bounds, form.Bounds);
            Assert.Equal(windowed, form.SavedBounds);

            form.ToggleFullscreen();
            Assert.False(form.IsFullscreen);
            Assert.Equal(windowed, form.Bounds);

            form.Close();
            Assert.False(form.Visible);
            Assert.False(form.IsDisposed);
            settings.DisposeAsync().AsTask().GetAwaiter().GetResult();
        });
    }

    // Korisnik ne bira vizualizatore: u prozoru nema prečica za to, a ostali tasteri rade kao u glavnom prozoru.
    [Fact]
    public void Window_HasNoVisualizerChoice_AndPlayerKeysWork()
    {
        Assert.Equal(ShortcutAction.None, ShortcutCatalog.Find(Forms.Keys.Space, ShortcutScope.VisualizationWindow));
        Assert.Equal(ShortcutAction.None, ShortcutCatalog.Find(Forms.Keys.Back, ShortcutScope.VisualizationWindow));
        Assert.Equal(ShortcutAction.ExitFullscreen, ShortcutCatalog.Find(Forms.Keys.Escape, ShortcutScope.VisualizationWindow));
        Assert.Equal(ShortcutAction.Play, ShortcutCatalog.Find(Forms.Keys.X, ShortcutScope.VisualizationWindow));

        RunOnSta(() =>
        {
            var settings = CreateSettings();
            using var form = new VisualizationForm(CreatePlayer(), settings, _ => false)
            {
                StartPosition = Forms.FormStartPosition.Manual,
                Location = new Point(OffScreen, OffScreen),
            };
            form.Show();
            form.RenderFrame();

            Assert.NotNull(form.CurrentVisualizer);
            Assert.Contains(form.CurrentVisualizer, VisualizerPresets.All);
            Assert.Equal(2, form.ContextMenuStrip!.Items.Count);
            settings.DisposeAsync().AsTask().GetAwaiter().GetResult();
        });
    }

    [Fact]
    public void QualityChange_ResizesInternalImage()
    {
        RunOnSta(() =>
        {
            var settings = CreateSettings();
            using var form = new VisualizationForm(CreatePlayer(), settings, _ => false)
            {
                StartPosition = Forms.FormStartPosition.Manual,
                Location = new Point(OffScreen, OffScreen),
            };
            form.Show();
            form.ClientSize = new Size(960, 540);

            settings.Set(VisualizationQualitySetting.Instance, VisualizationQuality.Low);
            Forms.Application.DoEvents();

            Assert.Equal(new Size(320, 180), form.InternalSize);
            settings.DisposeAsync().AsTask().GetAwaiter().GetResult();
        });
    }

    private static RecordingPlayer CreatePlayer() =>
        new(PlaylistSet.Empty, new TransitionSnapshot(TimeSpan.Zero, TimeSpan.FromHours(1), IsPaused: false, IsRunning: false, []));

    private static SettingsService CreateSettings() => new(
        new SettingsCatalog([.. PlaybackSettings.All, .. AudioSettings.All, .. YouTubeSettings.All, .. SearchSettings.All, .. VuknamP.Video.Settings.VideoSettings.All, .. UiSettings.All]),
        new FakeSettingsStore(),
        new FakeTimeProvider());

    private static void RunOnSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Forms.Application.SetUnhandledExceptionMode(Forms.UnhandledExceptionMode.ThrowException, threadScope: true);
                action();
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
}
