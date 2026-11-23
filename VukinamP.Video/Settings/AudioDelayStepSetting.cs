using VukinamP.Core.Settings;

namespace VukinamP.Video.Settings;

/// <summary>Za koliko prečice (Ctrl+Plus, Ctrl+Minus) menjaju kašnjenje zvuka.</summary>
public sealed class AudioDelayStepSetting : IntegerSetting
{
    public const int MinStep = 10;
    public const int MaxStep = 500;
    public const int DefaultStep = 50;

    private const int DisplayOrder = 40;
    private const int EditorIncrement = 10;

    private AudioDelayStepSetting()
        : base(
            key: "video.audioDelayStep",
            group: SettingGroups.Video,
            displayName: "Audio delay step",
            defaultValue: DefaultStep,
            min: MinStep,
            max: MaxStep,
            description: "How much one press of Ctrl+Plus or Ctrl+Minus changes the audio delay.",
            order: DisplayOrder,
            increment: EditorIncrement,
            unit: AudioDelaySetting.Milliseconds)
    {
    }

    public static AudioDelayStepSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
