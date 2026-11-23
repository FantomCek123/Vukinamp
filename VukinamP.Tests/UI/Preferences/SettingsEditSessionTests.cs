using Microsoft.Extensions.Time.Testing;
using VukinamP.Audio.Settings;
using VukinamP.Sources.Settings;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Settings;
using VukinamP.Playback.TrackTransitions;
using VukinamP.Tests.Settings;
using VukinamP.UI.Preferences;
using VukinamP.UI.Settings;

namespace VukinamP.Tests.UI.Preferences;

public sealed class SettingsEditSessionTests : IAsyncDisposable
{
    private readonly SettingsService _settings = new(
        new SettingsCatalog([.. PlaybackSettings.All, .. AudioSettings.All, .. YouTubeSettings.All, .. SearchSettings.All, .. VukinamP.Video.Settings.VideoSettings.All, .. UiSettings.All]),
        new FakeSettingsStore(),
        new FakeTimeProvider());

    public ValueTask DisposeAsync() => _settings.DisposeAsync();

    [Fact]
    public void NewSession_ShowsCurrentValues_WithoutChanges()
    {
        _settings.Set(AntiRepeatCountSetting.Instance, 20);

        var session = new SettingsEditSession(_settings);

        Assert.Equal(20, session.GetValue(AntiRepeatCountSetting.Instance));
        Assert.False(session.HasChanges);
        Assert.All(_settings.Catalog.Definitions, definition => Assert.False(session.IsModified(definition)));
    }

    [Fact]
    public void SetValue_IsPendingUntilApply()
    {
        var session = new SettingsEditSession(_settings);

        session.SetValue(AntiRepeatCountSetting.Instance, 30);

        Assert.True(session.IsModified(AntiRepeatCountSetting.Instance));
        Assert.True(session.HasChanges);
        Assert.Equal(AntiRepeatCountSetting.Instance.DefaultValue, _settings.GetValue(AntiRepeatCountSetting.Instance));
    }

    [Fact]
    public void SetValue_BackToCurrent_IsNotAChange()
    {
        var session = new SettingsEditSession(_settings);

        session.SetValue(AntiRepeatCountSetting.Instance, 30);
        session.SetValue(AntiRepeatCountSetting.Instance, AntiRepeatCountSetting.Instance.DefaultValue);

        Assert.False(session.HasChanges);
    }

    [Fact]
    public void Apply_AppliesOnlyModifiedValues_InOneNotification()
    {
        var session = new SettingsEditSession(_settings);
        var events = new List<SettingsChangedEventArgs>();
        _settings.Changed += (_, args) => events.Add(args);

        session.SetValue(AntiRepeatCountSetting.Instance, 30);
        session.SetValue(TrackTransitionModeSetting.Instance, TrackTransitionMode.Gapless);
        var result = session.Apply();

        Assert.True(result.Succeeded);
        Assert.Equal(30, _settings.GetValue(AntiRepeatCountSetting.Instance));
        Assert.Equal(TrackTransitionMode.Gapless, _settings.GetValue(TrackTransitionModeSetting.Instance));
        var notification = Assert.Single(events);
        Assert.Equal(2, notification.Changes.Length);
        Assert.False(session.HasChanges);
    }

    [Fact]
    public void Apply_WithoutChanges_DoesNothing()
    {
        var session = new SettingsEditSession(_settings);
        var raised = false;
        _settings.Changed += (_, _) => raised = true;

        var result = session.Apply();

        Assert.True(result.Succeeded);
        Assert.False(raised);
    }

    [Fact]
    public void Apply_InvalidValue_AppliesNothing_AndKeepsEdits()
    {
        var session = new SettingsEditSession(_settings);

        session.SetValue(AntiRepeatCountSetting.Instance, 30);
        session.SetValue(PauseAfterFailuresSetting.Instance, PauseAfterFailuresSetting.Instance.Max + 1);
        var result = session.Apply();

        Assert.False(result.Succeeded);
        var error = Assert.Single(result.Errors);
        Assert.Same(PauseAfterFailuresSetting.Instance, error.Definition);
        Assert.Equal(AntiRepeatCountSetting.Instance.DefaultValue, _settings.GetValue(AntiRepeatCountSetting.Instance));
        Assert.Equal(30, session.GetValue(AntiRepeatCountSetting.Instance));
        Assert.False(session.Validate(PauseAfterFailuresSetting.Instance).IsValid);
        Assert.True(session.HasChanges);
    }

    [Fact]
    public void IsEnabled_UsesUnappliedValues()
    {
        var session = new SettingsEditSession(_settings);
        Assert.True(session.IsEnabled(CrossfadeDurationSetting.Instance));

        session.SetValue(TrackTransitionModeSetting.Instance, TrackTransitionMode.Gapless);

        Assert.False(session.IsEnabled(CrossfadeDurationSetting.Instance));
        Assert.True(_settings.IsEnabled(CrossfadeDurationSetting.Instance));
    }

    [Fact]
    public void ResetToDefaults_ChangesOnlyGivenSettings_AndDoesNotApply()
    {
        _settings.Set(TransitionSharpnessSetting.Instance, 80);
        _settings.Set(AntiRepeatCountSetting.Instance, 40);
        var session = new SettingsEditSession(_settings);

        session.ResetToDefaults(_settings.Catalog.GetDefinitions(SettingGroups.Transition));

        Assert.True(session.IsDefault(TransitionSharpnessSetting.Instance));
        Assert.Equal(40, session.GetValue(AntiRepeatCountSetting.Instance));
        Assert.Equal(80, _settings.GetValue(TransitionSharpnessSetting.Instance));
        Assert.True(session.IsModified(TransitionSharpnessSetting.Instance));
    }

    [Fact]
    public void Revert_DiscardsEdits()
    {
        var session = new SettingsEditSession(_settings);
        session.SetValue(AntiRepeatCountSetting.Instance, 30);

        session.Revert();

        Assert.False(session.HasChanges);
        Assert.Equal(AntiRepeatCountSetting.Instance.DefaultValue, session.GetValue(AntiRepeatCountSetting.Instance));
    }

    [Fact]
    public void Sync_TakesExternalChange_ForUntouchedSetting()
    {
        var session = new SettingsEditSession(_settings);

        _settings.Set(ShowQueueSetting.Instance, true);
        var changed = session.Sync();

        Assert.True(changed);
        Assert.Equal(true, session.GetValue(ShowQueueSetting.Instance));
        Assert.False(session.HasChanges);
    }

    [Fact]
    public void Sync_KeepsUserEdit_WhenSameSettingChangesOutside()
    {
        var session = new SettingsEditSession(_settings);
        session.SetValue(AntiRepeatCountSetting.Instance, 30);

        _settings.Set(AntiRepeatCountSetting.Instance, 50);
        session.Sync();

        Assert.Equal(30, session.GetValue(AntiRepeatCountSetting.Instance));
        Assert.True(session.IsModified(AntiRepeatCountSetting.Instance));
    }

    [Fact]
    public void Sync_AfterApply_DoesNotOverwriteLaterEdits()
    {
        var session = new SettingsEditSession(_settings);
        session.SetValue(AntiRepeatCountSetting.Instance, 30);
        session.Apply();

        session.SetValue(AntiRepeatCountSetting.Instance, 35);
        session.Sync();

        Assert.Equal(35, session.GetValue(AntiRepeatCountSetting.Instance));
    }

    [Fact]
    public void SettingOutsideCatalog_IsRejected()
    {
        var session = new SettingsEditSession(_settings);
        var outside = new TestSettings.TestCount();

        Assert.Throws<ArgumentException>(() => session.GetValue(outside));
        Assert.Throws<ArgumentException>(() => session.SetValue(outside, 1));
    }
}
