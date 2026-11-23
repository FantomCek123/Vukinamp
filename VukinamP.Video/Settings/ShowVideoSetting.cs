using VukinamP.Core.Settings;

namespace VukinamP.Video.Settings;

/// <summary>Da li se slika iz video fajlova prikazuje (prozor "Video").</summary>
public sealed class ShowVideoSetting : ChoiceSetting<VideoDisplayMode>
{
    private const int DisplayOrder = 10;

    private ShowVideoSetting()
        : base(
            key: "video.show",
            group: SettingGroups.Video,
            displayName: "Show video",
            defaultValue: VideoDisplayMode.Auto,
            choices:
            [
                SettingChoice.Of(VideoDisplayMode.Auto, "When the track has video"),
                SettingChoice.Of(VideoDisplayMode.Never, "Never (sound only)"),
            ],
            description: "When a track with video starts (MP4 and other video files), the Video window opens and shows "
                + "the picture in sync with the sound. YouTube tracks are always sound only.",
            order: DisplayOrder)
    {
    }

    public static ShowVideoSetting Instance { get; } = new();
}
