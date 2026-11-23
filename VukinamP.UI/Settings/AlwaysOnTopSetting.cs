using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Svi prozori plejera (glavni, plejlista, "Video", pretraga, dijalozi) ostaju iznad ostalih prozora; jedno
/// podešavanje za sve (zahtev korisnika posle koraka 34), podrazumevano isključeno. Menja se i iz menija glavnog i
/// prozora "Video" (Ctrl+A).
/// </summary>
public sealed class AlwaysOnTopSetting : BooleanSetting
{
    private const int DisplayOrder = 3;

    private AlwaysOnTopSetting()
        : base(
            key: "windows.alwaysOnTop",
            group: SettingGroups.Windows,
            displayName: "Always on top",
            defaultValue: false,
            description: "Keeps all VukinamP windows (main, playlist, Video, Search) above other windows. Ctrl+A in the "
                + "main window or the Video window switches it.",
            order: DisplayOrder)
    {
    }

    public static AlwaysOnTopSetting Instance { get; } = new();
}
