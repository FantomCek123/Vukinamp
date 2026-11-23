using VukinamP.Core.Settings;

namespace VukinamP.Video.Settings;

/// <summary>Da li pesma sa slikom kreće u prozoru (stalne veličine, pored glavnog) ili preko celog ekrana.</summary>
public sealed class VideoStartSizeSetting : ChoiceSetting<VideoStartSize>
{
    private const int DisplayOrder = 50;

    private VideoStartSizeSetting()
        : base(
            key: "video.startSize",
            group: SettingGroups.Video,
            displayName: "When a track with video starts",
            defaultValue: VideoStartSize.Window,
            choices:
            [
                SettingChoice.Of(VideoStartSize.Window, "Show it in the Video window"),
                SettingChoice.Of(VideoStartSize.Fullscreen, "Show it in full screen"),
            ],
            description: "The Video window has one size, next to the main window. Full screen: every track with video "
                + "starts on the whole screen (Esc goes back to the window). While you watch in full screen, the next "
                + "track stays in full screen; a minimized window stays minimized.",
            order: DisplayOrder)
    {
    }

    public static VideoStartSizeSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
