using VuknamP.Core.Settings;
using VuknamP.Sources.FileSearch;

namespace VuknamP.Sources.Settings;

/// <summary>Podešavanja pretrage fajlova (prozor "Search"); composition root ih dodaje u katalog.</summary>
public static class SearchSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        SearchDefaultFilterSetting.Instance,
        SearchUseEverythingSetting.Instance,
        SearchMatchCaseSetting.Instance,
        SearchMatchWholeWordSetting.Instance,
        SearchMatchPathSetting.Instance,
        SearchMatchDiacriticsSetting.Instance,
        SearchRegexSetting.Instance,
    ];

    /// <summary>Prekidači pretrage iz menija "Search".</summary>
    public static FileSearchOptions GetFileSearchOptions(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new FileSearchOptions(
            settings.GetValue(SearchMatchCaseSetting.Instance),
            settings.GetValue(SearchMatchWholeWordSetting.Instance),
            settings.GetValue(SearchMatchPathSetting.Instance),
            settings.GetValue(SearchMatchDiacriticsSetting.Instance),
            settings.GetValue(SearchRegexSetting.Instance));
    }

    /// <summary>Filter sa kojim se prozor "Search" otvara.</summary>
    public static FileSearchFilter GetDefaultSearchFilter(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return settings.GetValue(SearchDefaultFilterSetting.Instance);
    }

    /// <summary>Da li pretraga koristi Everything kad radi.</summary>
    public static bool GetUseEverything(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return settings.GetValue(SearchUseEverythingSetting.Instance);
    }
}
