using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Za koliko tasteri H i G (i stavke menija) pomeraju titlove.</summary>
public sealed class SubtitleDelayStepSetting : IntegerSetting
{
    public const int DefaultStep = 100;
    public const int MinStep = 10;
    public const int MaxStep = 2000;

    private const int DisplayOrder = 50;
    private const int EditorIncrement = 10;

    private SubtitleDelayStepSetting()
        : base(
            key: "subtitles.delayStep",
            group: SettingGroups.Subtitles,
            displayName: "Subtitle delay step",
            defaultValue: DefaultStep,
            min: MinStep,
            max: MaxStep,
            description: "How much one press of H (subtitles later) or G (subtitles earlier) moves the subtitles. The "
                + "delay is kept for each subtitle file while VukinamP runs.",
            order: DisplayOrder,
            increment: EditorIncrement,
            unit: "ms")
    {
    }

    public static SubtitleDelayStepSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => SubtitleSettings.AreShown(valueOf);
}
