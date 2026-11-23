using Microsoft.Extensions.Time.Testing;
using VukinamP.Audio.Settings;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Settings;
using VukinamP.Sources.Settings;
using VukinamP.Tests.Settings;
using VukinamP.UI.Settings;
using VukinamP.Video.Settings;

namespace VukinamP.Tests.Video;

public sealed class VideoSettingsTests
{
    [Fact]
    public void AllVideoSettings_AreInVideoGroup_WithUniqueOrder()
    {
        Assert.All(VideoSettings.All, definition => Assert.Equal(SettingGroups.Video, definition.Group));
        Assert.Equal(VideoSettings.All.Count, VideoSettings.All.Select(definition => definition.Order).Distinct().Count());
    }

    [Fact]
    public void VideoPage_IsBetweenPlayerAndWindows_SubtitlesRightAfterIt()
    {
        var catalog = new SettingsCatalog(
            [.. PlaybackSettings.All, .. AudioSettings.All, .. YouTubeSettings.All, .. SearchSettings.All, .. VideoSettings.All, .. UiSettings.All]);
        var groups = catalog.Groups.ToList();

        Assert.Equal(groups.IndexOf(SettingGroups.Player) + 1, groups.IndexOf(SettingGroups.Video));
        Assert.Equal(groups.IndexOf(SettingGroups.Video) + 1, groups.IndexOf(SettingGroups.Subtitles));
        Assert.Equal(groups.IndexOf(SettingGroups.Subtitles) + 1, groups.IndexOf(SettingGroups.Visualization));
        Assert.Equal(groups.IndexOf(SettingGroups.Visualization) + 1, groups.IndexOf(SettingGroups.Windows));
    }

    [Fact]
    public void Defaults_AsPlanned()
    {
        using var settings = CreateSettings();

        Assert.Equal(VideoDisplayMode.Auto, settings.Service.GetVideoDisplayMode());
        Assert.True(settings.Service.GetVideoSourceOptions().UseHardwareDecoding);
        Assert.Equal(TimeSpan.Zero, settings.Service.GetAudioDelay());
        Assert.Equal(50, settings.Service.GetValue(AudioDelayStepSetting.Instance));
        Assert.Equal(VideoStartSize.Window, settings.Service.GetValue(VideoStartSizeSetting.Instance));
        Assert.Equal(VideoAspectRatio.Auto, settings.Service.GetVideoAspectRatio());
        Assert.True(settings.Service.GetValue(FullscreenControlsSetting.Instance));
        Assert.True(settings.Service.GetValue(ShowTrackTitleSetting.Instance));
        Assert.Equal(VideoTitlePosition.Bottom, settings.Service.GetValue(TrackTitlePositionSetting.Instance));
    }

    [Fact]
    public void AlwaysOnTop_IsOneSettingForAllWindows_OffByDefault()
    {
        Assert.DoesNotContain(VideoSettings.All, definition => definition.Key.Contains("alwaysOnTop", StringComparison.OrdinalIgnoreCase));
        Assert.False(AlwaysOnTopSetting.Instance.DefaultValue);
    }

    [Fact]
    public void Page_HasAllPlannedSettings_InOrder()
    {
        Assert.Equal(
            [
                "video.show", "video.hardwareDecoding", "video.audioDelay", "video.audioDelayStep", "video.startSize",
                "video.aspectRatio", "video.fullscreenControls", "video.showTitle", "video.titlePosition",
            ],
            VideoSettings.All.OrderBy(definition => definition.Order).Select(definition => definition.Key));
        Assert.Equal(4, VideoAspectRatioSetting.Instance.Choices.Count);
        Assert.Equal(2, VideoStartSizeSetting.Instance.Choices.Count);
    }

    [Fact]
    public void Ranges_AsPlanned()
    {
        Assert.Equal(-5000, AudioDelaySetting.Instance.Min);
        Assert.Equal(5000, AudioDelaySetting.Instance.Max);
        Assert.Equal("ms", AudioDelaySetting.Instance.Unit);
        Assert.Equal(10, AudioDelayStepSetting.Instance.Min);
        Assert.Equal(500, AudioDelayStepSetting.Instance.Max);
        Assert.False(AudioDelaySetting.Instance.Validate(5001).IsValid);
        Assert.False(AudioDelayStepSetting.Instance.Validate(5).IsValid);
    }

    [Fact]
    public void AudioDelay_IsRememberedAsMilliseconds()
    {
        using var settings = CreateSettings();

        settings.Service.Set(AudioDelaySetting.Instance, -120);

        Assert.Equal(TimeSpan.FromMilliseconds(-120), settings.Service.GetAudioDelay());
    }

    [Fact]
    public void WithVideoOff_OtherVideoSettingsAreDisabled()
    {
        object Never(ISettingDefinition definition) =>
            definition == ShowVideoSetting.Instance ? VideoDisplayMode.Never : definition.DefaultValue;
        object Auto(ISettingDefinition definition) => definition.DefaultValue;

        foreach (var definition in VideoSettings.All.Where(definition => definition != ShowVideoSetting.Instance))
        {
            Assert.False(definition.IsEnabled(Never));
            Assert.True(definition.IsEnabled(Auto));
        }

        Assert.True(ShowVideoSetting.Instance.IsEnabled(Never));
    }

    private static TestSettings CreateSettings() => new();

    private sealed class TestSettings : IDisposable
    {
        public SettingsService Service { get; } = new(new SettingsCatalog(VideoSettings.All), new FakeSettingsStore(), new FakeTimeProvider());

        public void Dispose() => Service.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
