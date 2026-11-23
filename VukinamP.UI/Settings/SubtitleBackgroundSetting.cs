using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Poluprovidna tamna traka iza titlova.</summary>
public sealed class SubtitleBackgroundSetting : BooleanSetting
{
    private const int DisplayOrder = 48;

    private SubtitleBackgroundSetting()
        : base(
            key: "subtitles.background",
            group: SettingGroups.Subtitles,
            displayName: "Add a background",
            defaultValue: false,
            description: "A see-through dark box behind the subtitles.",
            order: DisplayOrder)
    {
    }

    public static SubtitleBackgroundSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => SubtitleSettings.AreShown(valueOf);
}