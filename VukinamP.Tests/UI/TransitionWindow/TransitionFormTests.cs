using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Core.Playlists;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Settings;
using VukinamP.Playback.Transitions;
using VukinamP.Tests.Settings;
using VukinamP.UI.TransitionWindow;

namespace VukinamP.Tests.UI.TransitionWindow;

public sealed class TransitionFormTests
{
    private const string SnapshotsVariable = "VUKINAMP_SNAPSHOTS";
    private const int OffScreen = -20000;

    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    [Fact]
    public void Form_ShowsTransitionSettingsFromCatalog_AndPlayerState()
    {
        RunOnSta(() =>
        {
            using var settings = new SettingsScope();
            var player = new RecordingPlayer(ThreePlaylists(), Transition(TimeSpan.FromMinutes(15), isPaused: false));
            using var form = new TransitionForm(player, settings.Service) { Location = new Point(OffScreen, OffScreen) };
            form.Show();
            Application.DoEvents();

            Assert.Equal(settings.Service.Catalog.GetDefinitions(SettingGroups.Transition), form.SettingDefinitions);
            Assert.Equal(3, form.Chart.PlaylistCount);
            Assert.Equal(0.25, form.Chart.MarkerFraction, 9);
            Assert.Equal((int)Hour.TotalSeconds, form.TimeSlider.Maximum);
            Assert.Equal(15 * 60, form.TimeSlider.Value);
            Assert.Equal(30 * 60, form.TimeSlider.TickFrequency);
            Assert.Equal("Pause", form.PauseButtonText);
            Assert.True(form.CanSkip);
            Assert.Contains("Now: A 50% / B 50%", FindLabels(form));

            SaveSnapshot(form, "transition.png");
        });
    }

    [Fact]
    public void Buttons_SendTransitionCommandsToPlayer()
    {
        RunOnSta(() =>
        {
            using var settings = new SettingsScope();
            var player = new RecordingPlayer(ThreePlaylists(), Transition(TimeSpan.FromMinutes(10), isPaused: false));
            using var form = new TransitionForm(player, settings.Service) { Location = new Point(OffScreen, OffScreen) };
            form.Show();

            FindButton(form, "Reset").PerformClick();
            FindButton(form, "Pause").PerformClick();
            FindButton(form, "Next playlist").PerformClick();

            player.SetTransition(Transition(TimeSpan.FromMinutes(10), isPaused: true));
            Assert.Equal("Resume", form.PauseButtonText);
            FindButton(form, "Resume").PerformClick();

            Assert.Equal(["ResetTransition", "PauseTransition", "SkipToNextPlaylist", "ResumeTransition"], player.Commands);
        });
    }

    [Fact]
    public void LastPlaylist_CannotSkip_AndStartCannotReset()
    {
        RunOnSta(() =>
        {
            using var settings = new SettingsScope();
            var player = new RecordingPlayer(ThreePlaylists(), Transition(Hour, isPaused: false));
            using var form = new TransitionForm(player, settings.Service) { Location = new Point(OffScreen, OffScreen) };
            form.Show();

            Assert.False(form.CanSkip);
            Assert.True(FindButton(form, "Reset").Enabled);

            player.SetTransition(Transition(TimeSpan.Zero, isPaused: false));
            Assert.True(form.CanSkip);
            Assert.False(FindButton(form, "Reset").Enabled);
        });
    }

    [Fact]
    public void SettingChangedElsewhere_UpdatesSliderAndEditor()
    {
        RunOnSta(() =>
        {
            using var settings = new SettingsScope();
            var player = new RecordingPlayer(ThreePlaylists(), Transition(TimeSpan.FromMinutes(10), isPaused: false));
            using var form = new TransitionForm(player, settings.Service) { Location = new Point(OffScreen, OffScreen) };
            form.Show();

            settings.Service.Set(TransitionDurationSetting.Instance, TimeSpan.FromMinutes(90));
            Application.DoEvents();

            Assert.Equal(90 * 60, form.TimeSlider.Maximum);
            Assert.Contains(FindNumbers(form), number => number.Value == 90);
        });
    }

    [Fact]
    public void EditingSetting_AppliesItAtOnce()
    {
        RunOnSta(() =>
        {
            using var settings = new SettingsScope();
            var player = new RecordingPlayer(ThreePlaylists(), Transition(TimeSpan.FromMinutes(10), isPaused: false));
            using var form = new TransitionForm(player, settings.Service) { Location = new Point(OffScreen, OffScreen) };
            form.Show();

            // Polja su redom: trajanje (min), pa naglost.
            var numbers = FindNumbers(form).ToList();
            numbers[1].Value = 80;

            Assert.Equal(80, settings.Service.GetValue(TransitionSharpnessSetting.Instance));
            Assert.Empty(player.Commands);
        });
    }

    private static PlaylistSet ThreePlaylists() =>
        new([
            new Playlist(PlaylistId.New(), "A", []),
            new Playlist(PlaylistId.New(), "B", []),
            new Playlist(PlaylistId.New(), "C", []),
        ]);

    private static TransitionSnapshot Transition(TimeSpan elapsed, bool isPaused) =>
        new(elapsed, Hour, isPaused, IsRunning: !isPaused, TransitionSchedule.Default.GetWeights(elapsed, 3));

    private static IEnumerable<Control> All(Control root) =>
        root.Controls.Cast<Control>().SelectMany(child => All(child).Prepend(child));

    private static Button FindButton(Form form, string text) => All(form).OfType<Button>().Single(button => button.Text == text);

    private static List<string> FindLabels(Form form) => [.. All(form).OfType<Label>().Select(label => label.Text)];

    private static IEnumerable<NumericUpDown> FindNumbers(Form form) => All(form).OfType<NumericUpDown>();

    // Snimak za ručni pregled izgleda, samo kad je zadat folder (kao u testovima dijaloga podešavanja).
    private static void SaveSnapshot(Form form, string name)
    {
        var snapshots = Environment.GetEnvironmentVariable(SnapshotsVariable);
        if (string.IsNullOrEmpty(snapshots))
        {
            return;
        }

        Application.DoEvents();
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
        bitmap.Save(Path.Combine(snapshots, name));
    }

    private static void RunOnSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                // Izuzetak u obradi poruke prozora izlazi napolje i obara test, umesto da ga WinForms proguta.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);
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

    private sealed class SettingsScope : IDisposable
    {
        public SettingsService Service { get; } =
            new(new SettingsCatalog(PlaybackSettings.All), new FakeSettingsStore(), new FakeTimeProvider());

        public void Dispose() => Service.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
