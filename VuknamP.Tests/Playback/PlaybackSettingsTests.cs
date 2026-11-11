using VuknamP.Core.Settings;
using VuknamP.Infrastructure.Settings;
using VuknamP.Playback.Failures;
using VuknamP.Playback.Ordering;
using VuknamP.Playback.Session;
using VuknamP.Playback.Settings;
using VuknamP.Playback.Transitions;
using VuknamP.Tests.Infrastructure;
using VuknamP.Tests.Settings;

namespace VuknamP.Tests.Playback;

public sealed class PlaybackSettingsTests
{
    private static SettingsService CreateService(FakeSettingsStore? store = null) =>
        new(new SettingsCatalog(PlaybackSettings.All), store ?? new FakeSettingsStore());

    [Fact]
    public void All_FormsAValidCatalog_WithUniqueKeysAndValidDefaults()
    {
        var catalog = new SettingsCatalog(PlaybackSettings.All);

        Assert.Equal(PlaybackSettings.All.Count, catalog.Definitions.Count);
        foreach (var definition in catalog.Definitions)
        {
            Assert.True(definition.ValidateValue(definition.DefaultValue).IsValid, definition.Key);
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName), definition.Key);
        }
    }

    [Fact]
    public void All_ContainsTransitionSettingsInTransitionGroup()
    {
        var catalog = new SettingsCatalog(PlaybackSettings.All);

        var transition = catalog.GetDefinitions(SettingGroups.Transition);

        Assert.Equal(
            ["transition.duration", "transition.sharpness", "transition.curveType"],
            transition.Select(d => d.Key));
    }

    [Fact]
    public async Task Defaults_ProduceDefaultOptions()
    {
        await using var service = CreateService();

        var schedule = service.GetTransitionSchedule();

        Assert.Equal(TransitionSchedule.DefaultDuration, schedule.Duration);
        Assert.Equal(TransitionCurveOptions.Default, schedule.Options);
        Assert.Same(CosineTransitionCurve.Instance, schedule.Curve);
        Assert.Equal(TrackOrderOptions.Default, service.GetTrackOrderOptions());
        Assert.Equal(TrackFailureOptions.Default, service.GetTrackFailureOptions());
        Assert.Equal(SessionSaveOptions.Default, service.GetSessionSaveOptions());
    }

    [Fact]
    public async Task ChangedSettings_AreReflectedInOptionsImmediately()
    {
        await using var service = CreateService();

        service.Set(TransitionDurationSetting.Instance, TimeSpan.FromMinutes(30));
        service.Set(TransitionSharpnessSetting.Instance, 80);
        service.Set(AntiRepeatCountSetting.Instance, 3);
        service.Set(PauseAfterFailuresSetting.Instance, TrackFailureOptions.Disabled);
        service.Set(SessionSaveIntervalSetting.Instance, TimeSpan.FromMinutes(1));

        var schedule = service.GetTransitionSchedule();
        Assert.Equal(TimeSpan.FromMinutes(30), schedule.Duration);
        Assert.Equal(80, schedule.Options.Sharpness);
        Assert.Equal(3, service.GetTrackOrderOptions().AntiRepeatCount);
        Assert.False(service.GetTrackFailureOptions().IsPauseEnabled);
        Assert.Equal(TimeSpan.FromMinutes(1), service.GetSessionSaveOptions().Interval);
    }

    [Fact]
    public async Task Schedule_FromSettings_GivesDocumentedWeights()
    {
        await using var service = CreateService();
        service.Set(TransitionDurationSetting.Instance, TimeSpan.FromMinutes(60));

        var weights = service.GetTransitionSchedule().GetWeights(TimeSpan.FromMinutes(15), playlistCount: 3);

        Assert.Equal(0.5, weights[0], precision: 6);
        Assert.Equal(0.5, weights[1], precision: 6);
        Assert.Equal(0.0, weights[2], precision: 6);
    }

    [Theory]
    [InlineData(TransitionCurveOptions.MinSharpness - 1)]
    [InlineData(TransitionCurveOptions.MaxSharpness + 1)]
    public async Task Sharpness_OutOfRange_IsRejected(int sharpness)
    {
        await using var service = CreateService();

        var result = service.Set(TransitionSharpnessSetting.Instance, sharpness);

        Assert.False(result.Succeeded);
        Assert.Equal(TransitionCurveOptions.DefaultSharpness, service.GetValue(TransitionSharpnessSetting.Instance));
    }

    [Fact]
    public async Task TransitionDuration_OutOfRange_IsRejected()
    {
        await using var service = CreateService();

        Assert.False(service.Set(TransitionDurationSetting.Instance, TimeSpan.FromSeconds(30)).Succeeded);
        Assert.False(service.Set(TransitionDurationSetting.Instance, TimeSpan.FromHours(25)).Succeeded);
        Assert.True(service.Set(TransitionDurationSetting.Instance, TransitionDurationSetting.MinDuration).Succeeded);
        Assert.True(service.Set(TransitionDurationSetting.Instance, TransitionDurationSetting.MaxDuration).Succeeded);
    }

    [Fact]
    public async Task AntiRepeatAndFailureLimits_MatchOptionRanges()
    {
        await using var service = CreateService();

        Assert.True(service.Set(AntiRepeatCountSetting.Instance, TrackOrderOptions.MaxAntiRepeatCount).Succeeded);
        Assert.False(service.Set(AntiRepeatCountSetting.Instance, TrackOrderOptions.MaxAntiRepeatCount + 1).Succeeded);
        Assert.True(service.Set(PauseAfterFailuresSetting.Instance, TrackFailureOptions.MaxConsecutiveFailures).Succeeded);
        Assert.False(service.Set(PauseAfterFailuresSetting.Instance, TrackFailureOptions.MaxConsecutiveFailures + 1).Succeeded);
        Assert.True(service.Set(SessionSaveIntervalSetting.Instance, SessionSaveOptions.MinInterval).Succeeded);
        Assert.False(service.Set(SessionSaveIntervalSetting.Instance, SessionSaveOptions.MaxInterval + TimeSpan.FromSeconds(1)).Succeeded);
    }

    [Fact]
    public void Curves_Create_ReturnsCosineAndRejectsUnknownKind()
    {
        Assert.Same(CosineTransitionCurve.Instance, TransitionCurves.Create(TransitionCurveKind.Cosine));
        Assert.Throws<ArgumentOutOfRangeException>(() => TransitionCurves.Create((TransitionCurveKind)999));
    }

    [Fact]
    public async Task CurveSetting_OffersEveryCurveKind()
    {
        await using var service = CreateService();
        var offered = ((IChoiceSetting)TransitionCurveSetting.Instance).Choices.Select(c => c.Value).ToHashSet();

        foreach (var kind in Enum.GetValues<TransitionCurveKind>())
        {
            Assert.Contains(kind, offered);
            Assert.NotNull(TransitionCurves.Create(kind));
        }
    }

    [Fact]
    public async Task Settings_SurviveSaveAndLoadThroughJsonFile()
    {
        using var directory = new TempDirectory();
        var path = directory.Combine("settings.json");
        var catalog = new SettingsCatalog(PlaybackSettings.All);
        using var store = new JsonSettingsStore(path, catalog);

        await using (var first = new SettingsService(catalog, store))
        {
            first.Set(TransitionDurationSetting.Instance, TimeSpan.FromMinutes(45));
            first.Set(TransitionSharpnessSetting.Instance, 70);
            first.Set(PauseAfterFailuresSetting.Instance, 0);
        }

        await using var second = new SettingsService(catalog, store);
        var load = await second.LoadAsync();

        Assert.Equal(SettingsLoadSource.Main, load.Source);
        Assert.Empty(load.Issues);
        Assert.Equal(TimeSpan.FromMinutes(45), second.GetTransitionSchedule().Duration);
        Assert.Equal(70, second.GetTransitionSchedule().Options.Sharpness);
        Assert.False(second.GetTrackFailureOptions().IsPauseEnabled);
        Assert.Equal(TrackOrderOptions.DefaultAntiRepeatCount, second.GetTrackOrderOptions().AntiRepeatCount);
    }
}
