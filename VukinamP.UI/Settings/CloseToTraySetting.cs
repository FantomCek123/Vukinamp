using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Zatvaranje prozora (X, Alt+F4) ga samo skriva u tray, a muzika svira dalje; program se zatvara stavkom "Exit".
/// Podrazumevano isključeno: X zatvara program, kao do sada.
/// </summary>
public sealed class CloseToTraySetting : BooleanSetting
{
    private const int DisplayOrder = 2;

    private CloseToTraySetting()
        : base(
            key: "windows.closeToTray",
            group: SettingGroups.Windows,
            displayName: "Close to tray",
            defaultValue: false,
            description: "Closing the window keeps VukinamP playing in the notification area. Use Exit in the menu to "
                + "close it.",
            order: DisplayOrder)
    {
    }

    public static CloseToTraySetting Instance { get; } = new();
}
