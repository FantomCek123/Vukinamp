using VukinamP.Core.Settings;

namespace VukinamP.Sources.Settings;

/// <summary>Pretraga razlikuje velika i mala slova (meni "Search", Ctrl+I).</summary>
public sealed class SearchMatchCaseSetting : BooleanSetting
{
    private const int DisplayOrder = 30;

    private SearchMatchCaseSetting()
        : base(
            key: "search.matchCase",
            group: SettingGroups.Search,
            displayName: "Match case",
            defaultValue: false,
            description: "Upper and lower case letters are different (Search menu, Ctrl+I).",
            order: DisplayOrder)
    {
    }

    public static SearchMatchCaseSetting Instance { get; } = new();
}
