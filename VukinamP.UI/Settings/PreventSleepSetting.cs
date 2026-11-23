using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Dok muzika svira, računar ne ide u spavanje (ekran i dalje sme da se ugasi). U pauzi i kad plejer stoji, Windows
/// radi po svojim podešavanjima.
/// </summary>
public sealed class PreventSleepSetting : BooleanSetting
{
    private const int DisplayOrder = 4;

    private PreventSleepSetting()
        : base(
            key: "windows.preventSleep",
            group: SettingGroups.Windows,
            displayName: "Prevent sleep while playing",
            defaultValue: true,
            description: "Keeps the computer from going to sleep while music is playing. The screen can still turn off.",
            order: DisplayOrder)
    {
    }

    public static PreventSleepSetting Instance { get; } = new();
}
