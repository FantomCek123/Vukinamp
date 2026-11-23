using VukinamP.Core.Settings;
using VukinamP.Sources.Subtitles;

namespace VukinamP.UI.Settings;

/// <summary>Jezik titlova koji se prvi traži na internetu ("Check for subtitles online").</summary>
public sealed class SubtitleLanguageSetting : ChoiceSetting<SubtitleLanguage>
{
    private const int DisplayOrder = 12;

    private SubtitleLanguageSetting()
        : base(
            key: "subtitles.language",
            group: SettingGroups.Subtitles,
            displayName: "Preferred subtitle language",
            defaultValue: SubtitleLanguage.Serbian,
            choices: SubtitleLanguages.All.Select(info => SettingChoice.Of(info.Language, info.Name)),
            description: "The language searched first by \"Subtitles > Check for subtitles online\" in the Video menu.",
            order: DisplayOrder)
    {
    }

    public static SubtitleLanguageSetting Instance { get; } = new();
}