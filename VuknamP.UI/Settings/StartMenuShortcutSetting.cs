using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>
/// Prečica u Start meniju (vidi <see cref="Shell.AppShortcuts"/>): VuknamP se pokreće iz Start menija i Windows
/// pretrage ("vuknamp"), bez instalacije. Podrazumevano uključeno (zahtev korisnika).
/// </summary>
public sealed class StartMenuShortcutSetting : BooleanSetting
{
    private const int DisplayOrder = 11;

    private StartMenuShortcutSetting()
        : base(
            key: "windows.startMenuShortcut",
            group: SettingGroups.Windows,
            displayName: "Start menu shortcut",
            defaultValue: true,
            description: "Puts VuknamP in the Start menu, so pressing the Windows key and typing \"vuknamp\" finds it. "
                + "If the VuknamP folder is moved, the shortcut is fixed the next time VuknamP starts. Turning this off "
                + "removes the shortcut.",
            order: DisplayOrder)
    {
    }

    public static StartMenuShortcutSetting Instance { get; } = new();
}
