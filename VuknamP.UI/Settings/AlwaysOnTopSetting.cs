using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>Prozori plejera ostaju iznad ostalih prozora. Menja se i iz menija glavnog prozora (Ctrl+A).</summary>
public sealed class AlwaysOnTopSetting : BooleanSetting
{
    private const int DisplayOrder = 3;

    private AlwaysOnTopSetting()
        : base(
            key: "windows.alwaysOnTop",
            group: SettingGroups.Windows,
            displayName: "Always on top",
            defaultValue: false,
            description: "Keeps the VuknamP windows above other windows.",
            order: DisplayOrder)
    {
    }

    public static AlwaysOnTopSetting Instance { get; } = new();
}
