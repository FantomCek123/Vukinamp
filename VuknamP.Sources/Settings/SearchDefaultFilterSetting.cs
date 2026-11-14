using VuknamP.Core.Settings;
using VuknamP.Sources.FileSearch;

namespace VuknamP.Sources.Settings;

/// <summary>
/// Filter sa kojim se prozor "Search" otvara prvi put posle pokretanja; podrazumevano Everything (svi fajlovi i
/// folderi; odluka korisnika posle koraka 31b, ranije Audio).
/// </summary>
public sealed class SearchDefaultFilterSetting : ChoiceSetting<FileSearchFilter>
{
    private const int DisplayOrder = 10;

    private SearchDefaultFilterSetting()
        : base(
            key: "search.defaultFilter",
            group: SettingGroups.Search,
            displayName: "Default filter",
            defaultValue: FileSearchFilter.Everything,
            choices: FileSearchFilters.All.Select(filter => SettingChoice.Of(filter, FileSearchFilters.GetDisplayName(filter))),
            description: "The filter the Search window (Ctrl+F) starts with. The Search menu in that window changes it until VuknamP is closed.",
            order: DisplayOrder)
    {
    }

    public static SearchDefaultFilterSetting Instance { get; } = new();
}
