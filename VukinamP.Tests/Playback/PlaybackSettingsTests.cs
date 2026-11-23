using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Failures;
using VukinamP.Playback.Normalization;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Session;
using VukinamP.Playback.Settings;
using VukinamP.Playback.TrackTransitions;
using VukinamP.Playback.Transitions;
using VukinamP.Tests.Infrastructure;
using VukinamP.Tests.Settings;

namespace VukinamP.Tests.Playback;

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
    public void All_ContainsNormalizationAndTrackTransitionSettingsInSoundGroup()
    {
        var catalog = new SettingsCatalog(PlaybackSettings.All);

        var sound = catalog.GetDefinitions(SettingGroups.Sound);

        Assert.Equal(
            [
                "sound.normalization",
                "sound.normalizationMode",
                "sound.normalizationTarget",
                "sound.normalizationMaxBoost",
                "sound.trackTransition",
                "sound.crossfadeDuration",
            ],
            sound.Select(d => d.Key));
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
        Assert.Equal(TrackTransitionOptions.Default, service.GetTrackTransitionOptions());
        Assert.Equal(TrackTransitionMode.Crossfade, service.GetTrackTransitionOptions().Mode);
        Assert.Equal(TimeSpan.FromSeconds(5), service.GetTrackTransitionOptions().Overlap);
        Assert.Equal(NormalizationOptions.Default, service.GetNormalizationOptions());
        Assert.True(service.GetNormalizationOptions().IsEnabled);
        Assert.Equal(-18, service.GetNormalizationOptions().TargetLoudness);
        Assert.Equal(12, service.GetNormalizationOptions().MaxBoost);
        Assert.Equal(TimeSpan.FromSeconds(5), service.GetSeekStep());
    }

    [Fact]
    public async Task SeekStep_IsInPlayerGroupAndLimited()
    {
        await using var service = CreateService();

        Assert.Equal(SettingGroups.Player, SeekStepSetting.Instance.Group);
        Assert.True(service.Set(SeekStepSetting.Instance, TimeSpan.FromSeconds(10)).Succeeded);
        Assert.Equal(TimeSpan.FromSeconds(10), service.GetSeekStep());
        Assert.False(service.Set(SeekStepSetting.Instance, TimeSpan.Zero).Succeeded);
        Assert.False(service.Set(SeekStepSetting.Instance, SeekStepSetting.MaxStep + TimeSpan.FromSeconds(1)).Succeeded);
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
        service.Set(CrossfadeDurationSetting.Instance, TimeSpan.FromSeconds(8));

        var schedule = service.GetTransitionSchedule();
        Assert.Equal(TimeSpan.FromMinutes(30), schedule.Duration);
        Assert.Equal(80, schedule.Options.Sharpness);
        Assert.Equal(3, service.GetTrackOrderOptions().AntiRepeatCount);
        Assert.False(service.GetTrackFailureOptions().IsPauseEnabled);
        Assert.Equal(TimeSpan.FromMinutes(1), service.GetSessionSaveOptions().Interval);
        Assert.Equal(TimeSpan.FromSeconds(8), service.GetTrackTransitionOptions().Overlap);

        service.Set(TrackTransitionModeSetting.Instance, TrackTransitionMode.Gapless);

        var transition = service.GetTrackTransitionOptions();
        Assert.Equal(TrackTransitionMode.Gapless, transition.Mode);
        Assert.Equal(TimeSpan.FromSeconds(8), transition.CrossfadeDuration);
        Assert.Equal(TimeSpan.Zero, transition.Overlap);
    }

    [Fact]
    public async Task NormalizationSettings_AreReflectedInOptionsImmediately()
    {
        await using var service = CreateService();

        service.Set(NormalizationTargetSetting.Instance, -14);
        service.Set(NormalizationMaxBoostSetting.Instance, 6);

        var options = service.GetNormalizationOptions();
        Assert.True(options.IsEnabled);
        Assert.Equal(-14, options.TargetLoudness);
        Assert.Equal(6, options.MaxBoost);

        service.Set(NormalizationEnabledSetting.Instance, false);

        Assert.False(service.GetNormalizationOptions().IsEnabled);
        Assert.Equal(-14, service.GetNormalizationOptions().TargetLoudness);
    }

    [Fact]
    public async Task NormalizationTargetAndMaxBoost_AreEnabledOnlyWithNormalization()
    {
        await using var service = CreateService();

        // Podrazumevano se izjednačava sa prethodnom pesmom, pa cilj u LUFS nema uticaja.
        Assert.Equal(NormalizationMode.MatchPrevious, service.GetNormalizationOptions().Mode);
        Assert.False(service.IsEnabled(NormalizationTargetSetting.Instance));
        Assert.True(service.IsEnabled(NormalizationModeSetting.Instance));
        Assert.True(service.IsEnabled(NormalizationMaxBoostSetting.Instance));

        service.Set(NormalizationModeSetting.Instance, NormalizationMode.Target);
        Assert.True(service.IsEnabled(NormalizationTargetSetting.Instance));
        Assert.Equal(NormalizationMode.Target, service.GetNormalizationOptions().Mode);

        service.Set(NormalizationEnabledSetting.Instance, false);

        Assert.False(service.IsEnabled(NormalizationTargetSetting.Instance));
        Assert.False(service.IsEnabled(NormalizationModeSetting.Instance));
        Assert.False(service.IsEnabled(NormalizationMaxBoostSetting.Instance));
        Assert.True(service.IsEnabled(NormalizationEnabledSetting.Instance));
    }

    [Fact]
    public async Task NormalizationLimits_MatchOptionRanges()
    {
        await using var service = CreateService();

        Assert.True(service.Set(NormalizationTargetSetting.Instance, NormalizationOptions.MinTargetLoudness).Succeeded);
        Assert.True(service.Set(NormalizationTargetSetting.Instance, NormalizationOptions.MaxTargetLoudness).Succeeded);
        Assert.False(service.Set(NormalizationTargetSetting.Instance, NormalizationOptions.MinTargetLoudness - 1).Succeeded);
        Assert.False(service.Set(NormalizationTargetSetting.Instance, NormalizationOptions.MaxTargetLoudness + 1).Succeeded);
        Assert.True(service.Set(NormalizationMaxBoostSetting.Instance, NormalizationOptions.LowestMaxBoost).Succeeded);
        Assert.True(service.Set(NormalizationMaxBoostSetting.Instance, NormalizationOptions.HighestMaxBoost).Succeeded);
        Assert.False(service.Set(NormalizationMaxBoostSetting.Instance, NormalizationOptions.LowestMaxBoost - 1).Succeeded);
        Assert.False(service.Set(NormalizationMaxBoostSetting.Instance, NormalizationOptions.HighestMaxBoost + 1).Succeeded);
    }

    [Fact]
    public async Task CrossfadeDuration_IsEnabledOnlyWithCrossfade()
    {
        await using var service = CreateService();

        Assert.True(service.IsEnabled(CrossfadeDurationSetting.Instance));
        Assert.True(service.IsEnabled(TrackTransitionModeSetting.Instance));

        service.Set(TrackTransitionModeSetting.Instance, TrackTransitionMode.Gapless);

        Assert.False(service.IsEnabled(CrossfadeDurationSetting.Instance));
        Assert.True(service.IsEnabled(TrackTransitionModeSetting.Instance));

        // Dijalog prosleđuje i vrednosti koje još nisu primenjene.
        Assert.True(CrossfadeDurationSetting.Instance.IsEnabled(definition =>
            definition == TrackTransitionModeSetting.Instance ? TrackTransitionMode.Crossfade : service.GetValueObject(definition)));
    }

    [Fact]
    public async Task CrossfadeDuration_LimitsMatchOptions()
    {
        await using var service = CreateService();

        Assert.True(service.Set(CrossfadeDurationSetting.Instance, TrackTransitionOptions.MinCrossfadeDuration).Succeeded);
        Assert.True(service.Set(CrossfadeDurationSetting.Instance, TrackTransitionOptions.MaxCrossfadeDuration).Succeeded);
        Assert.False(service.Set(CrossfadeDurationSetting.Instance, TimeSpan.Zero).Succeeded);
        Assert.False(service.Set(CrossfadeDurationSetting.Instance, TrackTransitionOptions.MaxCrossfadeDuration + TimeSpan.FromSeconds(1)).Succeeded);
    }

    [Fact]
    public void TrackTransitionModeSetting_OffersEveryMode()
    {
        var offered = ((IChoiceSetting)TrackTransitionModeSetting.Instance).Choices.Select(c => c.Value).ToHashSet();

        foreach (var mode in Enum.GetValues<TrackTransitionMode>())
        {
            Assert.Contains(mode, offered);
        }
    }

    [Fact]
    public void TrackTransitionOptions_OutOfRange_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrackTransitionOptions { CrossfadeDuration = TimeSpan.FromSeconds(0.5) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrackTransitionOptions { CrossfadeDuration = TimeSpan.FromSeconds(13) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrackTransitionOptions { Mode = (TrackTransitionMode)99 });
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
