using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Debljina obruba slova titlova (obrub se vidi i na svetloj slici).</summary>
public sealed class SubtitleOutlineSetting : ChoiceSetting<SubtitleOutline>
{
    private const int DisplayOrder = 42;

    private SubtitleOutlineSetting()
        : base(
            key: "subtitles.outline",
            group: SettingGroups.Subtitles,
            displayName: "Outline thickness",
            defaultValue: SubtitleOutline.Normal,
            choices:
            [
                SettingChoice.Of(SubtitleOutline.None, "None"),
                SettingChoice.Of(SubtitleOutline.Thin, "Thin"),
                SettingChoice.Of(SubtitleOutline.Normal, "Normal"),
                SettingChoice.Of(SubtitleOutline.Thick, "Thick"),
            ],
            description: "The outline around the letters keeps them readable on a bright picture.",
            order: DisplayOrder)
    {
    }

    public static SubtitleOutlineSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => SubtitleSettings.AreShown(valueOf);
}