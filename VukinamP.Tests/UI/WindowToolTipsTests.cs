using VukinamP.UI;
using VukinamP.UI.MainWindow;
using VukinamP.UI.PlaylistWindow;

namespace VukinamP.Tests.UI;

public sealed class WindowToolTipsTests
{
    [Fact]
    public void EveryMainWindowControl_HasDescription()
    {
        foreach (var part in Enum.GetValues<MainWindowPart>().Where(part => part is not (MainWindowPart.None or MainWindowPart.TitleBar)))
        {
            Assert.False(string.IsNullOrWhiteSpace(WindowToolTips.Get(part)), part.ToString());
        }

        Assert.Empty(WindowToolTips.Get(MainWindowPart.None));
    }

    [Fact]
    public void EveryPlaylistButton_HasDescription()
    {
        foreach (var part in Enum.GetValues<PlaylistWindowPart>().Where(part => part is not (PlaylistWindowPart.None or PlaylistWindowPart.TitleBar)))
        {
            Assert.False(string.IsNullOrWhiteSpace(WindowToolTips.Get(part)), part.ToString());
        }
    }

    [Fact]
    public void Descriptions_IncludeShortcut()
    {
        Assert.Equal("Play (X)", WindowToolTips.Get(MainWindowPart.Play));
        Assert.Equal("Add selected tracks to queue (Q)", WindowToolTips.Get(PlaylistWindowPart.EnqueueButton));
    }
}
