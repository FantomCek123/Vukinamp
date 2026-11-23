using VukinamP.Core.Settings;

namespace VukinamP.Video.Settings;

/// <summary>Položaj natpisa na slici (naziv pesme i obaveštenja).</summary>
public sealed class TrackTitlePositionSetting : ChoiceSetting<VideoTitlePosition>
{
    private const int DisplayOrder = 90;

    private TrackTitlePositionSetting()
        : base(
            key: "video.titlePosition",
            group: SettingGroups.Video,
            displayName: "Title position",
            defaultValue: VideoTitlePosition.Bottom,
            choices:
            [
                SettingChoice.Of(VideoTitlePosition.Bottom, "Bottom"),
                SettingChoice.Of(VideoTitlePosition.Top, "Top"),
            ],
            description: "Where the track title and short messages (audio delay, aspect ratio, snapshot) appear on "
                + "the picture.",
            order: DisplayOrder)
    {
    }

    public static TrackTitlePositionSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
