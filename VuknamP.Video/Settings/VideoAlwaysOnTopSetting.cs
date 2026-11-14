using VuknamP.Core.Settings;

namespace VuknamP.Video.Settings;

/// <summary>Prozor "Video" iznad ostalih prozora (nezavisno od "Always on top" glavnog prozora).</summary>
public sealed class VideoAlwaysOnTopSetting : BooleanSetting
{
    private const int DisplayOrder = 100;

    private VideoAlwaysOnTopSetting()
        : base(
            key: "video.alwaysOnTop",
            group: SettingGroups.Video,
            displayName: "Video window always on top",
            defaultValue: false,
            description: "Keeps the Video window above other windows, for example while you work in another program. "
                + "Ctrl+A in the Video window and its menu switch it too.",
            order: DisplayOrder)
    {
    }

    public static VideoAlwaysOnTopSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
