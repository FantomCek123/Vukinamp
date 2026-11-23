using System.Globalization;
using VukinamP.Playback.Sleep;
using VukinamP.UI.SleepTimer;

namespace VukinamP.Tests.UI.SleepTimer;

public sealed class SleepTimerTextTests
{
    [Fact]
    public void Presets_AreValidTimerDurations_InOrder()
    {
        Assert.NotEmpty(SleepTimerText.Presets);
        Assert.All(SleepTimerText.Presets, preset => Assert.InRange(preset, SleepTimerRequest.MinDuration, SleepTimerRequest.MaxDuration));
        Assert.Equal(SleepTimerText.Presets.Order(), SleepTimerText.Presets);
    }

    [Fact]
    public void FormatPreset_IsReadable()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

            Assert.Equal("15 min", SleepTimerText.FormatPreset(TimeSpan.FromMinutes(15)));
            Assert.Equal("1 h 30 min", SleepTimerText.FormatPreset(TimeSpan.FromMinutes(90)));
            Assert.Equal("Sleep timer: 30 min", SleepTimerText.Started(SleepTimerRequest.AfterTime(TimeSpan.FromMinutes(30))));
            Assert.Equal("Sleep timer: after current track", SleepTimerText.Started(SleepTimerRequest.AfterTrack()));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData(725, "13 min left")]
    [InlineData(720, "12 min left")]
    [InlineData(61, "2 min left")]
    [InlineData(60, "1 min left")]
    [InlineData(45, "45 s left")]
    [InlineData(0.2, "1 s left")]
    [InlineData(3700, "1 h 2 min left")]
    public void Describe_RoundsUp(double seconds, string expected)
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

            Assert.Equal(expected, SleepTimerText.Describe(new SleepTimerSnapshot(SleepTimerMode.AfterTime, TimeSpan.FromSeconds(seconds), false)));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Describe_AfterTrack() =>
        Assert.Equal(SleepTimerText.AfterTrackText, SleepTimerText.Describe(new SleepTimerSnapshot(SleepTimerMode.AfterTrack, null, false)));

    [Theory]
    [InlineData("1", 1)]
    [InlineData(" 45 ", 45)]
    [InlineData("1440", 1440)]
    public void ParseMinutes_ValidWholeMinutes(string text, int minutes) =>
        Assert.Equal(TimeSpan.FromMinutes(minutes), SleepTimerText.ParseMinutes(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("1441")]
    [InlineData("-5")]
    [InlineData("1.5")]
    [InlineData("abc")]
    public void ParseMinutes_Invalid_IsNull(string? text) => Assert.Null(SleepTimerText.ParseMinutes(text));
}
