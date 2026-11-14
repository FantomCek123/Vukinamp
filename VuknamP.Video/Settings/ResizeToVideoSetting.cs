using VuknamP.Core.Settings;

namespace VuknamP.Video.Settings;

/// <summary>Kad krene nova pesma sa slikom, prozor "Video" dobija veličinu videa (Normal size).</summary>
public sealed class ResizeToVideoSetting : BooleanSetting
{
    private const int DisplayOrder = 50;

    private ResizeToVideoSetting()
        : base(
            key: "video.resizeToVideo",
            group: SettingGroups.Video,
            displayName: "Resize the window to the video",
            defaultValue: false,
            description: "When a new track with video starts, the Video window takes the size of the picture "
                + "(as Normal size, but never larger than the screen). Off: the window keeps the size you gave it.",
            order: DisplayOrder)
    {
    }

    public static ResizeToVideoSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
