using VukinamP.Core.Settings;

namespace VukinamP.Sources.Settings;

/// <summary>Traži se u celoj putanji, ne samo u imenu (meni "Search", Ctrl+U).</summary>
public sealed class SearchMatchPathSetting : BooleanSetting
{
    private const int DisplayOrder = 50;

    private SearchMatchPathSetting()
        : base(
            key: "search.matchPath",
            group: SettingGroups.Search,
            displayName: "Match path",
            defaultValue: false,
            description: "Search words are matched against the whole path, not only the file name (Search menu, Ctrl+U). A word with a backslash always matches the path.",
            order: DisplayOrder)
    {
    }

    public static SearchMatchPathSetting Instance { get; } = new();
}
