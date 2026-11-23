using System.Windows.Forms;
using VukinamP.Audio.Settings;
using VukinamP.Sources.Settings;
using VukinamP.Core.Settings;
using VukinamP.Playback.Settings;
using VukinamP.UI.Preferences;
using VukinamP.UI.Settings;
using VukinamP.UI.Shortcuts;

namespace VukinamP.Tests.UI.Preferences;

public sealed class PreferencesPagesTests
{
    private static readonly SettingsCatalog Catalog = new([.. PlaybackSettings.All, .. AudioSettings.All, .. YouTubeSettings.All, .. SearchSettings.All, .. UiSettings.All]);

    [Fact]
    public void Pages_FollowGroupOrder_ThenShortcuts()
    {
        var pages = PreferencesPages.Create(Catalog);

        Assert.Equal(
            [.. Catalog.Groups.Select(group => group.DisplayName), PreferencesPages.ShortcutsTitle],
            pages.Select(page => page.Title));
        Assert.Equal(SettingGroups.Transition, pages[0].Group);
        Assert.False(pages[^1].HasSettings);
        Assert.Equal(pages.Count, pages.Select(page => page.Id).Distinct().Count());
    }

    [Fact]
    public void EverySetting_IsOnExactlyOnePage()
    {
        var pages = PreferencesPages.Create(Catalog);

        foreach (var definition in Catalog.Definitions)
        {
            Assert.Single(pages, page => page.Group?.Id == definition.Group.Id);
        }
    }

    [Theory]
    [InlineData(ShortcutScope.MainWindow)]
    [InlineData(ShortcutScope.PlaylistEditor)]
    public void CtrlP_OpensPreferences_InBothWindows(ShortcutScope scope) =>
        Assert.Equal(ShortcutAction.ShowPreferences, ShortcutCatalog.Find(Keys.Control | Keys.P, scope));
}
