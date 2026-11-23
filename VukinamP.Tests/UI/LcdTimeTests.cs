using VukinamP.UI.MainWindow;

namespace VukinamP.Tests.UI;

public sealed class LcdTimeTests
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(225);

    [Fact]
    public void Elapsed_IsMinutesAndSeconds()
    {
        var time = LcdTime.Format(TimeSpan.FromSeconds(83), Duration, LcdTimeMode.Elapsed);

        Assert.Equal(new LcdTimeText(false, "0123", false), time);
    }

    [Fact]
    public void Elapsed_TruncatesSeconds()
    {
        Assert.Equal("0059", LcdTime.Format(TimeSpan.FromSeconds(59.99), Duration, LcdTimeMode.Elapsed).Digits);
        Assert.Equal("0000", LcdTime.Format(TimeSpan.Zero, null, LcdTimeMode.Elapsed).Digits);
    }

    [Fact]
    public void Remaining_IsDurationMinusPositionWithMinus()
    {
        var time = LcdTime.Format(TimeSpan.FromSeconds(83), Duration, LcdTimeMode.Remaining);

        Assert.Equal(new LcdTimeText(true, "0222", false), time);
    }

    [Fact]
    public void Remaining_WithoutKnownDuration_ShowsElapsed()
    {
        Assert.Equal(new LcdTimeText(false, "0123", false), LcdTime.Format(TimeSpan.FromSeconds(83), null, LcdTimeMode.Remaining));
        Assert.Equal(new LcdTimeText(false, "0123", false), LcdTime.Format(TimeSpan.FromSeconds(83), TimeSpan.Zero, LcdTimeMode.Remaining));
    }

    [Fact]
    public void Remaining_PastEnd_IsZero()
    {
        var time = LcdTime.Format(TimeSpan.FromSeconds(300), Duration, LcdTimeMode.Remaining);

        Assert.Equal(new LcdTimeText(true, "0000", false), time);
    }

    [Fact]
    public void NegativePosition_IsZero() =>
        Assert.Equal("0000", LcdTime.Format(TimeSpan.FromSeconds(-3), Duration, LcdTimeMode.Elapsed).Digits);

    [Fact]
    public void UpTo99Minutes_ShowsMinutesAndSeconds() =>
        Assert.Equal(new LcdTimeText(false, "9959", false), LcdTime.Format(TimeSpan.FromSeconds((99 * 60) + 59), null, LcdTimeMode.Elapsed));

    [Fact]
    public void From100Minutes_ShowsHoursAndMinutes()
    {
        Assert.Equal(new LcdTimeText(false, "0140", true), LcdTime.Format(TimeSpan.FromMinutes(100), null, LcdTimeMode.Elapsed));
        Assert.Equal(new LcdTimeText(false, "1203", true), LcdTime.Format(new TimeSpan(12, 3, 59), null, LcdTimeMode.Elapsed));
    }

    [Fact]
    public void Hours_AreCappedAt99() =>
        Assert.Equal(new LcdTimeText(false, "9959", true), LcdTime.Format(new TimeSpan(150, 59, 0), null, LcdTimeMode.Elapsed));

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(5.9, "0:05")]
    [InlineData(225, "3:45")]
    [InlineData(3723, "1:02:03")]
    [InlineData(-4, "0:00")]
    public void FormatDuration_IsShortClockText(double seconds, string expected) =>
        Assert.Equal(expected, LcdTime.FormatDuration(TimeSpan.FromSeconds(seconds)));
}
