using VukinamP.Core.Settings;

namespace VukinamP.UI.Saving;

/// <summary>Folderi u koje Ctrl+S kopira fajl kad je izabrano "To the preset folders" (može ih biti više).</summary>
public sealed class SaveFoldersSetting : FolderListSetting
{
    private const int DisplayOrder = 120;

    private SaveFoldersSetting()
        : base(
            key: "save.folders",
            group: SettingGroups.Player,
            displayName: "Save to folders",
            description: "With \"To the preset folders\", Ctrl+S copies the file to each of these folders. A folder "
                + "that does not exist is created. A file that is already there is not copied again; a different file "
                + "with the same name gets a number. With no folders, Ctrl+S asks where to save.",
            order: DisplayOrder)
    {
    }

    public static SaveFoldersSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(SaveFileModeSetting.Instance) is SaveFileMode.PresetFolders;
    }
}
