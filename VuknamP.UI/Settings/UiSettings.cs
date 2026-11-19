using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>Podešavanja prozora i Windows integracije; composition root ih dodaje u katalog uz podešavanja plejera.</summary>
public static class UiSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        ShowQueueSetting.Instance,
        SleepTimerActionSetting.Instance,
        MinimizeToTraySetting.Instance,
        CloseToTraySetting.Instance,
        AlwaysOnTopSetting.Instance,
        PreventSleepSetting.Instance,
        FileAssociationSetting.Instance,
        StartMenuShortcutSetting.Instance,
        DesktopShortcutSetting.Instance,
        ProcessPrioritySetting.Instance,
        StartupActionSetting.Instance,
        Saving.SaveFileModeSetting.Instance,
        Saving.SaveFoldersSetting.Instance,
        WindowFontSetting.Instance,
        .. SubtitleSettings.All,
        .. VisualizationSettings.All,
    ];
}
