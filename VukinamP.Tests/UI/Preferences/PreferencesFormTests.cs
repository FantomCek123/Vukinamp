using System.Drawing;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Audio.Settings;
using VukinamP.Sources.Settings;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Settings;
using VukinamP.Tests.Settings;
using VukinamP.UI.Preferences;
using VukinamP.UI.Settings;

namespace VukinamP.Tests.UI.Preferences;

public sealed class PreferencesFormTests
{
    private const string SnapshotsVariable = "VUKINAMP_SNAPSHOTS";
    private const int OffScreen = -20000;

    [Fact]
    public void EveryPage_IsBuiltFromTheCatalog()
    {
        RunOnSta(() =>
        {
            var catalog = new SettingsCatalog([.. PlaybackSettings.All, .. AudioSettings.All, .. YouTubeSettings.All, .. SearchSettings.All, .. VukinamP.Video.Settings.VideoSettings.All, .. UiSettings.All]);
            using var settings = new SettingsServiceScope(catalog);
            using var form = new PreferencesForm(settings.Service);
            form.CreateControl();

            // Snimci strana za ručni pregled izgleda: prozor se prikaže van ekrana samo kad je zadat folder.
            var snapshots = Environment.GetEnvironmentVariable(SnapshotsVariable);
            if (!string.IsNullOrEmpty(snapshots))
            {
                form.Location = new Point(OffScreen, OffScreen);
                form.Show();
            }

            foreach (var page in form.Pages)
            {
                Assert.True(form.SelectPage(page.Id));
                var expected = page.Group is { } group ? catalog.GetDefinitions(group).Count : 0;
                Assert.Equal(expected, form.SettingRowCount);

                if (!string.IsNullOrEmpty(snapshots))
                {
                    System.Windows.Forms.Application.DoEvents();
                    using var bitmap = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                    bitmap.Save(Path.Combine(snapshots, page.Id + ".png"));
                }
            }

            Assert.False(form.SelectPage("missing"));
        });
    }

    // Napuštanje strane prečica je rušilo program: spisak koji se zatvara javi promenu veličine kad kolona više nema.
    [Fact]
    public void LeavingShortcutsPage_DoesNotThrow()
    {
        RunOnSta(() =>
        {
            var catalog = new SettingsCatalog([.. PlaybackSettings.All, .. AudioSettings.All, .. YouTubeSettings.All, .. SearchSettings.All, .. VukinamP.Video.Settings.VideoSettings.All, .. UiSettings.All]);
            using var settings = new SettingsServiceScope(catalog);
            using var form = new PreferencesForm(settings.Service) { Location = new Point(OffScreen, OffScreen) };
            form.Show();

            foreach (var page in form.Pages.Where(page => page.HasSettings))
            {
                Assert.True(form.SelectPage(PreferencesPages.ShortcutsId));
                System.Windows.Forms.Application.DoEvents();
                Assert.True(form.SelectPage(page.Id));
                System.Windows.Forms.Application.DoEvents();
            }
        });
    }

    [Fact]
    public void SaveLogButton_ExistsOnlyWithAction_AndCallsItWithTheDialog()
    {
        RunOnSta(() =>
        {
            var catalog = new SettingsCatalog(UiSettings.All);
            using var settings = new SettingsServiceScope(catalog);
            using (var without = new PreferencesForm(settings.Service))
            {
                Assert.Null(without.SaveLogButton);
            }

            System.Windows.Forms.IWin32Window? owner = null;
            using var form = new PreferencesForm(settings.Service, window => owner = window) { Location = new Point(OffScreen, OffScreen) };
            form.Show();
            Assert.NotNull(form.SaveLogButton);
            Assert.Equal("Save log…", form.SaveLogButton.Text);

            form.SaveLogButton.PerformClick();
            Assert.Same(form, owner);
        });
    }

    private static void RunOnSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                // Izuzetak u obradi poruke prozora izlazi napolje i obara test, umesto da ga WinForms proguta.
                System.Windows.Forms.Application.SetUnhandledExceptionMode(
                    System.Windows.Forms.UnhandledExceptionMode.ThrowException,
                    threadScope: true);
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

    private sealed class SettingsServiceScope : IDisposable
    {
        public SettingsServiceScope(SettingsCatalog catalog) =>
            Service = new SettingsService(catalog, new FakeSettingsStore(), new FakeTimeProvider());

        public SettingsService Service { get; }

        public void Dispose() => Service.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
