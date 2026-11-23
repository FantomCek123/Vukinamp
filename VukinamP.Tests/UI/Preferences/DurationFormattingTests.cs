using System.Globalization;
using VukinamP.Core.Settings;
using VukinamP.Playback.Settings;
using VukinamP.Tests.Settings;
using VukinamP.UI.Preferences;

namespace VukinamP.Tests.UI.Preferences;

public sealed class DurationFormattingTests
{
    [Fact]
    public void Choose_TransitionLength_IsMinutes() =>
        Assert.Equal(DurationUnit.Minutes, DurationUnit.Choose(TransitionDurationSetting.Instance));

    [Fact]
    public void Choose_SecondsSettings_AreSeconds()
    {
        Assert.Equal(DurationUnit.Seconds, DurationUnit.Choose(CrossfadeDurationSetting.Instance));
        Assert.Equal(DurationUnit.Seconds, DurationUnit.Choose(SessionSaveIntervalSetting.Instance));
        Assert.Equal(DurationUnit.Seconds, DurationUnit.Choose(SeekStepSetting.Instance));
        Assert.Equal(DurationUnit.Seconds, DurationUnit.Choose(TestSettings.Delay));
    }

    [Fact]
    public void Choose_WholeHours_IsHours() =>
        Assert.Equal(DurationUnit.Hours, DurationUnit.Choose(new HoursSetting()));

    [Fact]
    public void Choose_FractionOfSecond_IsMilliseconds() =>
        Assert.Equal(DurationUnit.Milliseconds, DurationUnit.Choose(new MillisecondsSetting()));

    [Fact]
    public void Units_RoundTrip()
    {
        Assert.Equal(90m, DurationUnit.Minutes.ToUnits(TimeSpan.FromMinutes(90)));
        Assert.Equal(TimeSpan.FromMinutes(90), DurationUnit.Minutes.FromUnits(90m));
        Assert.Equal(1.5m, DurationUnit.Seconds.ToUnits(TimeSpan.FromMilliseconds(1500)));
    }

    [Theory]
    [InlineData(0, "0 s")]
    [InlineData(5, "5 s")]
    [InlineData(60, "1 min")]
    [InlineData(5400, "1 h 30 min")]
    [InlineData(3605, "1 h 5 s")]
    [InlineData(86400, "24 h")]
    [InlineData(1.5, "1.5 s")]
    [InlineData(-90, "-1 min 30 s")]
    public void DurationText_IsReadable(double seconds, string expected) =>
        Assert.Equal(expected, DurationText.Format(TimeSpan.FromSeconds(seconds), CultureInfo.InvariantCulture));

    private sealed class HoursSetting : DurationSetting
    {
        public HoursSetting()
            : base("test.hours", SettingGroups.Other, "Hours", TimeSpan.FromHours(2), TimeSpan.FromHours(1), TimeSpan.FromHours(24), TimeSpan.FromHours(1))
        {
        }
    }

    private sealed class MillisecondsSetting : DurationSetting
    {
        public MillisecondsSetting()
            : base(
                "test.milliseconds",
                SettingGroups.Other,
                "Milliseconds",
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromMilliseconds(250),
                TimeSpan.FromSeconds(5),
                TimeSpan.FromMilliseconds(250))
        {
        }
    }
}
