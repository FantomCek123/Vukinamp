using VukinamP.Core.Settings;

namespace VukinamP.Sources.Settings;

/// <summary>Reči se traže cele (meni "Search", Ctrl+B).</summary>
public sealed class SearchMatchWholeWordSetting : BooleanSetting
{
    private const int DisplayOrder = 40;

    private SearchMatchWholeWordSetting()
        : base(
            key: "search.matchWholeWord",
            group: SettingGroups.Search,
            displayName: "Match whole word",
            defaultValue: false,
            description: "A search word matches only whole words, not parts of longer words (Search menu, Ctrl+B).",
            order: DisplayOrder)
    {
    }

    public static SearchMatchWholeWordSetting Instance { get; } = new();
}
