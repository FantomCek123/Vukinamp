using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>Prečica "VuknamP" na desktopu (vidi <see cref="Shell.AppShortcuts"/>). Podrazumevano uključeno (zahtev korisnika).</summary>
public sealed class DesktopShortcutSetting : BooleanSetting
{
    private const int DisplayOrder = 12;

    private DesktopShortcutSetting()
        : base(
            key: "windows.desktopShortcut",
            group: SettingGroups.Windows,
            displayName: "Desktop shortcut",
            defaultValue: true,
            description: "Puts a VuknamP shortcut on the desktop. While this is on, a deleted shortcut comes back the "
                + "next time VuknamP starts; turn this off to remove it for good.",
            order: DisplayOrder)
    {
    }

    public static DesktopShortcutSetting Instance { get; } = new();
}
