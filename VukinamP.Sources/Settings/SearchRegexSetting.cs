using VukinamP.Core.Settings;

namespace VukinamP.Sources.Settings;

/// <summary>Tekst pretrage je regularni izraz (meni "Search", Ctrl+R).</summary>
public sealed class SearchRegexSetting : BooleanSetting
{
    private const int DisplayOrder = 70;

    private SearchRegexSetting()
        : base(
            key: "search.regex",
            group: SettingGroups.Search,
            displayName: "Enable regex",
            defaultValue: false,
            description: "The whole search text is a regular expression, for example ^01.*\\.mp3$ (Search menu, Ctrl+R).",
            order: DisplayOrder)
    {
    }

    public static SearchRegexSetting Instance { get; } = new();
}
