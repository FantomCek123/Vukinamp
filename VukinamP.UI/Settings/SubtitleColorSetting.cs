using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Boja teksta titlova.</summary>
public sealed class SubtitleColorSetting : ChoiceSetting<SubtitleColor>
{
    private const int DisplayOrder = 40;

    private SubtitleColorSetting()
        : base(
            key: "subtitles.color",
            group: SettingGroups.Subtitles,
            displayName: "Text color",
            defaultValue: SubtitleColor.White,
            choices:
            [
                SettingChoice.Of(SubtitleColor.White, "White"),
                SettingChoice.Of(SubtitleColor.Yellow, "Yellow"),
                SettingChoice.Of(SubtitleColor.Green, "Green"),
                SettingChoice.Of(SubtitleColor.Cyan, "Cyan"),
                SettingChoice.Of(SubtitleColor.LightGray, "Light gray"),
                SettingChoice.Of(SubtitleColor.Black, "Black"),
            ],
            description: "The color of the subtitle text (the outline color is set below).",
            order: DisplayOrder)
    {
    }

    public static SubtitleColorSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => SubtitleSettings.AreShown(valueOf);
}
