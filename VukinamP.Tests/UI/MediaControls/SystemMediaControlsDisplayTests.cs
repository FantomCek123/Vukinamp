using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.UI.MediaControls;

namespace VukinamP.Tests.UI.MediaControls;

/// <summary>Prave Windows medijske kontrole za prozor: dobijaju se, primaju stanje i položaj i uredno se zatvaraju.</summary>
public sealed class SystemMediaControlsDisplayTests
{
    [Fact]
    public void ControlsForWindow_AcceptStateAndTimeline()
    {
        RunOnSta(() =>
        {
            using var form = new Form { ShowInTaskbar = false };
            using var display = SystemMediaControlsDisplay.TryCreate(form.Handle, NullLogger.Instance);

            Assert.NotNull(display);
            display.Show(new MediaControlsState
            {
                State = MediaPlaybackState.Playing,
                Title = "Ćaletova pesma",
                Artist = "Đorđe Balašević",
                CanPause = true,
                CanStop = true,
                CanNext = true,
                CanPrevious = true,
            });
            display.ShowTimeline(new MediaTimeline(TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(4), CanSeek: true));
            display.Show(new MediaControlsState { State = MediaPlaybackState.Paused, Title = "Ćaletova pesma", Artist = "Đorđe Balašević" });
            display.ShowTimeline(null);
            display.Show(MediaControlsState.Closed);
        });
    }

    [Fact]
    public void InvalidWindow_GivesNoControls()
    {
        RunOnSta(() => Assert.Null(SystemMediaControlsDisplay.TryCreate(nint.Zero, NullLogger.Instance)));
    }

    private static void RunOnSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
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
