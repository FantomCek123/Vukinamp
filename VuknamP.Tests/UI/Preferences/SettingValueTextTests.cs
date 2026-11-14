using System.Globalization;
using VuknamP.Audio.Settings;
using VuknamP.Sources.Settings;
using VuknamP.Core.Settings;
using VuknamP.Playback.Settings;
using VuknamP.Playback.TrackTransitions;
using VuknamP.UI.Preferences;
using VuknamP.UI.Settings;

namespace VuknamP.Tests.UI.Preferences;

public sealed class SettingValueTextTests
{
    [Fact]
    public void Boolean_IsOnOrOff()
    {
        Assert.Equal("On", Format(ShowQueueSetting.Instance, true));
        Assert.Equal("Off", Format(ShowQueueSetting.Instance, false));
    }

    [Fact]
    public void Integer_HasUnit_WhenDefined()
    {
        Assert.Equal("10 tracks", Format(AntiRepeatCountSetting.Instance, 10));
        Assert.Equal("-18 LUFS", Format(NormalizationTargetSetting.Instance, -18));
        Assert.Equal("50", Format(TransitionSharpnessSetting.Instance, 50));
    }

    [Fact]
    public void Duration_IsReadable() =>
        Assert.Equal("1 h", Format(TransitionDurationSetting.Instance, TimeSpan.FromHours(1)));

    [Fact]
    public void Choice_IsDisplayName() =>
        Assert.Equal("Gapless", Format(TrackTransitionModeSetting.Instance, TrackTransitionMode.Gapless));

    [Fact]
    public void EveryDefault_HasText()
    {
        foreach (var definition in PlaybackSettings.All.Concat(AudioSettings.All).Concat(YouTubeSettings.All).Concat(SearchSettings.All).Concat(UiSettings.All))
        {
            Assert.False(string.IsNullOrWhiteSpace(Format(definition, definition.DefaultValue)));
        }
    }

    private static string Format(ISettingDefinition definition, object value) =>
        SettingValueText.Format(definition, value, CultureInfo.InvariantCulture);
}
