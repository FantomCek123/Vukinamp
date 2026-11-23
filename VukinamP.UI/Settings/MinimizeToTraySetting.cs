using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Minimizovanje skriva prozor u tray (nestaje sa trake zadataka). Podrazumevano isključeno: minimizovan prozor ostaje
/// na traci zadataka, sa dugmadima u pregledu.
/// </summary>
public sealed class MinimizeToTraySetting : BooleanSetting
{
    private const int DisplayOrder = 1;

    private MinimizeToTraySetting()
        : base(
            key: "windows.minimizeToTray",
            group: SettingGroups.Windows,
            displayName: "Minimize to tray",
            defaultValue: false,
            description: "Minimizing hides VukinamP from the taskbar; click its icon in the notification area to bring it back.",
            order: DisplayOrder)
    {
    }

    public static MinimizeToTraySetting Instance { get; } = new();
}
