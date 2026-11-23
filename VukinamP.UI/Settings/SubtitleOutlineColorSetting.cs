using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Boja obruba slova titlova.</summary>
public sealed class SubtitleOutlineColorSetting : ChoiceSetting<SubtitleColor>
{
    private const int DisplayOrder = 44;

    private SubtitleOutlineColorSetting()
        : base(
            key: "subtitles.outlineColor",
            group: SettingGroups.Subtitles,
            displayName: "Outline color",
            defaultValue: SubtitleColor.Black,
            choices:
            [
                SettingChoice.Of(SubtitleColor.Black, "Black"),
                SettingChoice.Of(SubtitleColor.DarkGray, "Dark gray"),
                SettingChoice.Of(SubtitleColor.White, "White"),
            ],
            description: "The color of the outline around the letters.",
            order: DisplayOrder)
    {
    }

    public static SubtitleOutlineColorSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) =>
        SubtitleSettings.AreShown(valueOf) && valueOf(SubtitleOutlineSetting.Instance) is not SubtitleOutline.None;
}