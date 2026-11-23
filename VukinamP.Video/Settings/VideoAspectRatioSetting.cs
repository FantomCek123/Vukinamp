using VukinamP.Core.Settings;

namespace VukinamP.Video.Settings;

/// <summary>Odnos stranica slike; menja se i iz menija prozora "Video" (taster A).</summary>
public sealed class VideoAspectRatioSetting : ChoiceSetting<VideoAspectRatio>
{
    private const int DisplayOrder = 60;

    private VideoAspectRatioSetting()
        : base(
            key: "video.aspectRatio",
            group: SettingGroups.Video,
            displayName: "Aspect ratio",
            defaultValue: VideoAspectRatio.Auto,
            choices:
            [
                SettingChoice.Of(VideoAspectRatio.Auto, "Auto (from the file)"),
                SettingChoice.Of(VideoAspectRatio.Wide, "16:9"),
                SettingChoice.Of(VideoAspectRatio.Standard, "4:3"),
                SettingChoice.Of(VideoAspectRatio.Stretch, "Stretch to the window"),
            ],
            description: "The shape of the picture. Auto keeps the shape the file asks for, with black bars where the "
                + "picture does not fill the window; Stretch fills the whole window.",
            order: DisplayOrder)
    {
    }

    public static VideoAspectRatioSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
