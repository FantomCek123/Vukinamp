using VuknamP.Core.Settings;

namespace VuknamP.Video.Settings;

/// <summary>Kakav je prozor "Video" kad krene nova pesma sa slikom: Half, Normal ili Double size, ceo ekran, ili kakav jeste.</summary>
public sealed class VideoStartSizeSetting : ChoiceSetting<VideoStartSize>
{
    private const int DisplayOrder = 50;

    private VideoStartSizeSetting()
        : base(
            key: "video.startSize",
            group: SettingGroups.Video,
            displayName: "Window size when a track starts",
            defaultValue: VideoStartSize.HalfSize,
            choices:
            [
                SettingChoice.Of(VideoStartSize.HalfSize, "Half size"),
                SettingChoice.Of(VideoStartSize.NormalSize, "Normal size (1×)"),
                SettingChoice.Of(VideoStartSize.DoubleSize, "Double size (2×)"),
                SettingChoice.Of(VideoStartSize.Fullscreen, "Full screen"),
                SettingChoice.Of(VideoStartSize.Keep, "Keep the size I gave it"),
            ],
            description: "Every time a track with video starts, the Video window takes this size (never larger than the "
                + "screen). While you watch in full screen, the next track stays in full screen; a minimized window "
                + "stays minimized.",
            order: DisplayOrder)
    {
    }

    public static VideoStartSizeSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
