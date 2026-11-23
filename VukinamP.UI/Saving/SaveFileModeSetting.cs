using VukinamP.Core.Settings;

namespace VukinamP.UI.Saving;

/// <summary>Da li Ctrl+S pita gde da sačuva fajl koji svira ili ga sam kopira u zadate foldere (zahtev korisnika).</summary>
public sealed class SaveFileModeSetting : ChoiceSetting<SaveFileMode>
{
    private const int DisplayOrder = 110;

    private SaveFileModeSetting()
        : base(
            key: "save.mode",
            group: SettingGroups.Player,
            displayName: "Ctrl+S saves the playing file",
            defaultValue: SaveFileMode.AskWhere,
            choices:
            [
                SettingChoice.Of(SaveFileMode.AskWhere, "Ask where to save it"),
                SettingChoice.Of(SaveFileMode.PresetFolders, "To the preset folders"),
            ],
            description: "Ctrl+S (or \"Save file…\" in the menu) saves a copy of the playing track or video; for a "
                + "YouTube track, the downloaded sound. \"Ask where\" opens a Save dialog each time; \"To the preset "
                + "folders\" copies it to every folder below, without asking.",
            order: DisplayOrder)
    {
    }

    public static SaveFileModeSetting Instance { get; } = new();
}
