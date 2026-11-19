using VuknamP.Core.Settings;
using VuknamP.UI.Settings;
using VuknamP.UI.SleepTimer;

namespace VuknamP.Tests.UI;

/// <summary>Podešavanja koraka 30: tray, uvek na vrhu, spavanje i šta radi sleep timer.</summary>
public sealed class WindowsSettingsTests
{
    public static TheoryData<ISettingDefinition, string, bool> WindowsFlags => new()
    {
        { MinimizeToTraySetting.Instance, "windows.minimizeToTray", false },
        { CloseToTraySetting.Instance, "windows.closeToTray", false },
        { AlwaysOnTopSetting.Instance, "windows.alwaysOnTop", false },
        { PreventSleepSetting.Instance, "windows.preventSleep", true },
        { StartMenuShortcutSetting.Instance, "windows.startMenuShortcut", true },
        { DesktopShortcutSetting.Instance, "windows.desktopShortcut", true },
    };

    [Theory]
    [MemberData(nameof(WindowsFlags))]
    public void WindowsFlags_KeyGroupDefault_AndInCatalog(ISettingDefinition definition, string key, bool defaultValue)
    {
        var flag = Assert.IsAssignableFrom<ISettingDefinition<bool>>(definition);

        Assert.Equal(key, flag.Key);
        Assert.Equal(SettingGroups.Windows, flag.Group);
        Assert.Equal(defaultValue, flag.DefaultValue);
        Assert.Contains(definition, UiSettings.All);
    }

    [Fact]
    public void WindowsGroup_OrderFollowsSpecification()
    {
        var keys = new SettingsCatalog(UiSettings.All).Definitions
            .Where(definition => definition.Group == SettingGroups.Windows)
            .Select(definition => definition.Key)
            .ToArray();

        Assert.Equal(
            ["windows.minimizeToTray", "windows.closeToTray", "windows.alwaysOnTop", "windows.preventSleep", "windows.fileAssociation", "windows.startMenuShortcut", "windows.desktopShortcut", "windows.font"],
            keys);
    }

    [Fact]
    public void SleepTimerAction_PauseByDefault_InPlayerGroup()
    {
        var setting = SleepTimerActionSetting.Instance;

        Assert.Equal("player.sleepTimerAction", setting.Key);
        Assert.Equal(SettingGroups.Player, setting.Group);
        Assert.Equal(SleepTimerAction.Pause, setting.DefaultValue);
        Assert.Contains(setting, UiSettings.All);
    }
}
