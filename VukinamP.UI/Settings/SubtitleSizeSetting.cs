using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Veličina titlova u procentima: 100% je oko 1/20 visine slike (raste sa prozorom i na celom ekranu).</summary>
public sealed class SubtitleSizeSetting : IntegerSetting
{
    public const int DefaultPercent = 100;
    public const int MinPercent = 50;
    public const int MaxPercent = 300;

    private const int DisplayOrder = 30;
    private const int EditorIncrement = 10;

    private SubtitleSizeSetting()
        : base(
            key: "subtitles.size",
            group: SettingGroups.Subtitles,
            displayName: "Size",
            defaultValue: DefaultPercent,
            min: MinPercent,
            max: MaxPercent,
            description: "The size of the subtitles; 100% fits the picture (it grows with full screen).",
            order: DisplayOrder,
            increment: EditorIncrement,
            unit: "%")
    {
    }

    public static SubtitleSizeSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => SubtitleSettings.AreShown(valueOf);
}
