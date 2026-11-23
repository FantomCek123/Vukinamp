using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Jedan font za tekst glavnog prozora i prozora plejliste (natpis pesme, displej tranzicije, naslovi, oznake dugmadi,
/// liste, kartice, filter); zahtev korisnika posle koraka 34. LCD vreme ostaje segmentno. Menja se odmah.
/// </summary>
public sealed class WindowFontSetting : FontFamilySetting
{
    private const int DisplayOrder = 20;

    public WindowFontSetting(Func<IReadOnlyList<string>>? listFamilies = null)
        : base(
            key: "windows.font",
            group: SettingGroups.Windows,
            displayName: "Window font",
            description: "The font of the text in the main window and the playlist window: the track title, the "
                + "playlists, the tabs and the captions. The time display keeps its digits.",
            order: DisplayOrder,
            listFamilies: listFamilies)
    {
    }

    public static WindowFontSetting Instance { get; } = new();
}
