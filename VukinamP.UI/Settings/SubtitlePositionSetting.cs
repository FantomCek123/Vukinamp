using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Koliko su titlovi podignuti od dna slike (VLC "Force subtitle position").</summary>
public sealed class SubtitlePositionSetting : IntegerSetting
{
    public const int MaxPixels = 500;

    private const int DisplayOrder = 49;
    private const int EditorIncrement = 5;

    private SubtitlePositionSetting()
        : base(
            key: "subtitles.position",
            group: SettingGroups.Subtitles,
            displayName: "Raise subtitles",
            defaultValue: 0,
            min: 0,
            max: MaxPixels,
            description: "How far above the bottom of the picture the subtitles are drawn (0: at the bottom).",
            order: DisplayOrder,
            increment: EditorIncrement,
            unit: "px")
    {
    }

    public static SubtitlePositionSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => SubtitleSettings.AreShown(valueOf);
}