using VukinamP.Core.Settings;
using VukinamP.Video.Playback;

namespace VukinamP.Video.Settings;

/// <summary>
/// Kašnjenje zvuka za usklađivanje slike i zvuka, u milisekundama; važi za sve video pesme i pamti se. Zvuk ostaje
/// sat, pa se pomera vremenska osa slike (<see cref="VideoTimeline.GetVideoTime"/>).
/// </summary>
public sealed class AudioDelaySetting : IntegerSetting
{
    public const string Milliseconds = "ms";

    private const int DisplayOrder = 30;
    private const int EditorIncrement = 10;

    private AudioDelaySetting()
        : base(
            key: "video.audioDelay",
            group: SettingGroups.Video,
            displayName: "Audio delay",
            defaultValue: 0,
            min: VideoTimeline.MinAudioDelayMilliseconds,
            max: VideoTimeline.MaxAudioDelayMilliseconds,
            description: "Lines the picture up with the sound. A positive value makes the sound come later than the "
                + "picture; use a negative value when the sound is late (for example with Bluetooth headphones). "
                + "Ctrl+Plus and Ctrl+Minus change it by the step below, Ctrl+0 resets it.",
            order: DisplayOrder,
            increment: EditorIncrement,
            unit: Milliseconds)
    {
    }

    public static AudioDelaySetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
