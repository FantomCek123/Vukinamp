using VukinamP.Core.Settings;

namespace VukinamP.Sources.Settings;

/// <summary>Slova sa kvačicama se razlikuju od osnovnih (meni "Search", Ctrl+M).</summary>
public sealed class SearchMatchDiacriticsSetting : BooleanSetting
{
    private const int DisplayOrder = 60;

    private SearchMatchDiacriticsSetting()
        : base(
            key: "search.matchDiacritics",
            group: SettingGroups.Search,
            displayName: "Match diacritics",
            defaultValue: false,
            description: "Letters with accents are different from plain letters; when off, \"cevapi\" also finds \"ćevapi\" (Search menu, Ctrl+M).",
            order: DisplayOrder)
    {
    }

    public static SearchMatchDiacriticsSetting Instance { get; } = new();
}
