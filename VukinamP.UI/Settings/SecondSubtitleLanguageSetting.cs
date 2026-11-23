using VukinamP.Core.Settings;
using VukinamP.Sources.Subtitles;

namespace VukinamP.UI.Settings;

/// <summary>Drugi jezik za pretragu titlova (kad na prvom nema ničega); može i bez njega.</summary>
public sealed class SecondSubtitleLanguageSetting : ChoiceSetting<SubtitleLanguage>
{
    private const int DisplayOrder = 14;

    private SecondSubtitleLanguageSetting()
        : base(
            key: "subtitles.language2",
            group: SettingGroups.Subtitles,
            displayName: "Second subtitle language",
            defaultValue: SubtitleLanguage.English,
            choices:
            [
                SettingChoice.Of(SubtitleLanguage.None, "(none)"),
                .. SubtitleLanguages.All.Select(info => SettingChoice.Of(info.Language, info.Name)),
            ],
            description: "Also searched online; its subtitles are listed after the preferred language.",
            order: DisplayOrder)
    {
    }

    public static SecondSubtitleLanguageSetting Instance { get; } = new();
}