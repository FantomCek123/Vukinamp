using VukinamP.Core.Settings;

namespace VukinamP.Video.Settings;

/// <summary>Traka sa komandama preko slike na celom ekranu, kad se pomeri miš.</summary>
public sealed class FullscreenControlsSetting : BooleanSetting
{
    private const int DisplayOrder = 70;

    private FullscreenControlsSetting()
        : base(
            key: "video.fullscreenControls",
            group: SettingGroups.Video,
            displayName: "Controls in full screen",
            defaultValue: true,
            description: "In full screen, moving the mouse shows a bar with Previous, Play/Pause, Stop, Next, the "
                + "position bar, the volume and a button back to the window. It hides again after 3 seconds.",
            order: DisplayOrder)
    {
    }

    public static FullscreenControlsSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
