using Microsoft.Extensions.Time.Testing;
using VuknamP.Audio.Settings;
using VuknamP.Core.Settings;
using VuknamP.Infrastructure.Settings;
using VuknamP.Playback.Settings;
using VuknamP.Sources.FileSearch;
using VuknamP.Sources.Settings;
using VuknamP.Tests.Settings;
using VuknamP.UI.Settings;

namespace VuknamP.Tests.Sources.FileSearch;

public sealed class SearchSettingsTests
{
    [Fact]
    public void AllSearchSettings_AreInSearchGroup_WithUniqueOrder()
    {
        Assert.All(SearchSettings.All, definition => Assert.Equal(SettingGroups.Search, definition.Group));
        Assert.Equal(SearchSettings.All.Count, SearchSettings.All.Select(definition => definition.Order).Distinct().Count());
        Assert.All(SearchSettings.All, definition => Assert.StartsWith("search.", definition.Key, StringComparison.Ordinal));
    }

    [Fact]
    public void Defaults_EverythingFilter_EverythingAllowed_AllSwitchesOff()
    {
        Assert.Equal(FileSearchFilter.Everything, SearchDefaultFilterSetting.Instance.DefaultValue);
        Assert.True(SearchUseEverythingSetting.Instance.DefaultValue);

        using var settings = CreateSettings();
        Assert.Equal(default, settings.Service.GetFileSearchOptions());
        Assert.Equal(FileSearchFilter.Everything, settings.Service.GetDefaultSearchFilter());
        Assert.True(settings.Service.GetUseEverything());
    }

    [Fact]
    public void DefaultFilter_OffersEveryFilter()
    {
        var offered = SearchDefaultFilterSetting.Instance.Choices.Select(choice => (FileSearchFilter)choice.Value).ToList();

        Assert.Equal(FileSearchFilters.All, offered);
    }

    [Fact]
    public void Options_FollowSettings()
    {
        using var settings = CreateSettings();

        settings.Service.Set(SearchMatchCaseSetting.Instance, true);
        settings.Service.Set(SearchMatchPathSetting.Instance, true);
        settings.Service.Set(SearchRegexSetting.Instance, true);

        Assert.Equal(new FileSearchOptions(MatchCase: true, false, MatchPath: true, false, Regex: true), settings.Service.GetFileSearchOptions());
    }

    [Fact]
    public void Catalog_WithEverySettingList_IsValid_AndSearchComesAfterYouTube()
    {
        var catalog = new SettingsCatalog([.. PlaybackSettings.All, .. AudioSettings.All, .. YouTubeSettings.All, .. SearchSettings.All, .. UiSettings.All]);
        var groups = catalog.Groups.ToList();

        Assert.Equal(groups.IndexOf(SettingGroups.YouTube) + 1, groups.IndexOf(SettingGroups.Search));
        Assert.Equal(groups.IndexOf(SettingGroups.Search) + 1, groups.IndexOf(SettingGroups.Player));
    }

    private static SettingsScope CreateSettings() => new();

    private sealed class SettingsScope : IDisposable
    {
        public SettingsService Service { get; } = new(new SettingsCatalog(SearchSettings.All), new FakeSettingsStore(), new FakeTimeProvider());

        public void Dispose() => Service.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
