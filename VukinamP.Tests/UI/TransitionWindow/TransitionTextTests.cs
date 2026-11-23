using System.Globalization;
using VukinamP.Playback.Player;
using VukinamP.UI.TransitionWindow;

namespace VukinamP.Tests.UI.TransitionWindow;

public sealed class TransitionTextTests : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;

    public TransitionTextTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _culture;

    [Fact]
    public void FormatWeights_OnePlaylist_IsHundredPercent() =>
        Assert.Equal("Rock 100%", TransitionText.FormatWeights(["Rock", "Jazz"], [1.0, 0.0]));

    [Fact]
    public void FormatWeights_TwoPlaylists_ShowsBothInOrder() =>
        Assert.Equal("Rock 60% / Jazz 40%", TransitionText.FormatWeights(["Rock", "Jazz", "Pop"], [0.6, 0.4, 0.0]));

    [Theory]
    [InlineData(1.0 / 3, 2.0 / 3, "A 33% / B 67%")]
    [InlineData(0.506, 0.494, "A 51% / B 49%")]
    [InlineData(0.5, 0.5, "A 50% / B 50%")]
    public void FormatWeights_PercentsAddUpToHundred(double first, double second, string expected) =>
        Assert.Equal(expected, TransitionText.FormatWeights(["A", "B"], [first, second]));

    [Fact]
    public void FormatWeights_TinyWeight_IsHidden() =>
        Assert.Equal("A 100%", TransitionText.FormatWeights(["A", "B"], [0.998, 0.002]));

    [Fact]
    public void FormatWeights_NoPlaylists_SaysSo()
    {
        Assert.Equal(TransitionText.NoPlaylists, TransitionText.FormatWeights([], []));
        Assert.Equal(TransitionText.NoPlaylists, TransitionText.FormatWeights(["A"], [0.0]));
    }

    [Fact]
    public void FormatWeights_LongName_IsShortenedWhenAsked()
    {
        var text = TransitionText.FormatWeights(["Very long playlist name", "B"], [0.5, 0.5], maxNameLength: 8);

        Assert.Equal("Very lo… 50% / B 50%", text);
        Assert.Equal("Very long playlist name 100%", TransitionText.FormatWeights(["Very long playlist name"], [1.0]));
    }

    [Theory]
    [InlineData(0, 60, "0/60 min")]
    [InlineData(23 * 60 + 59, 60, "23/60 min")]
    [InlineData(90 * 60, 60, "60/60 min")]
    [InlineData(-5, 45, "0/45 min")]
    [InlineData(65 * 60, 120, "1:05/2:00 h")]
    [InlineData(0, 90, "0/90 min")]
    [InlineData(30 * 60, 100, "0:30/1:40 h")]
    public void FormatShortClock_MinutesOrHours(int elapsedSeconds, int durationMinutes, string expected) =>
        Assert.Equal(expected, TransitionText.FormatShortClock(TimeSpan.FromSeconds(elapsedSeconds), TimeSpan.FromMinutes(durationMinutes)));

    [Fact]
    public void FormatClock_And_Progress()
    {
        Assert.Equal("0:23:10", TransitionText.FormatClock(new TimeSpan(0, 23, 10)));
        Assert.Equal("25:00:00", TransitionText.FormatClock(TimeSpan.FromHours(25)));
        Assert.Equal("0:00:00", TransitionText.FormatClock(TimeSpan.FromSeconds(-3)));
        Assert.Equal("0:23:10 / 1:00:00", TransitionText.FormatProgress(new TimeSpan(0, 23, 10), TimeSpan.FromHours(1)));
        Assert.Equal("1:00:00 / 1:00:00", TransitionText.FormatProgress(TimeSpan.FromHours(3), TimeSpan.FromHours(1)));
    }

    [Fact]
    public void FormatState_PausedWaitingRunningComplete()
    {
        var hour = TimeSpan.FromHours(1);
        var half = TimeSpan.FromMinutes(30);

        Assert.Equal(TransitionText.PausedState, TransitionText.FormatState(new TransitionSnapshot(half, hour, IsPaused: true, IsRunning: false, [])));
        Assert.Equal(TransitionText.PausedState, TransitionText.FormatState(new TransitionSnapshot(hour, hour, IsPaused: true, IsRunning: false, [])));
        Assert.Equal(TransitionText.CompleteState, TransitionText.FormatState(new TransitionSnapshot(hour, hour, IsPaused: false, IsRunning: true, [])));
        Assert.Equal(TransitionText.RunningState, TransitionText.FormatState(new TransitionSnapshot(half, hour, IsPaused: false, IsRunning: true, [])));
        Assert.Equal(TransitionText.WaitingState, TransitionText.FormatState(new TransitionSnapshot(half, hour, IsPaused: false, IsRunning: false, [])));
    }

    [Fact]
    public void FormatAxis_ZeroWithoutUnit()
    {
        Assert.Equal("0", TransitionText.FormatAxis(TimeSpan.Zero));
        Assert.Equal("15 min", TransitionText.FormatAxis(TimeSpan.FromMinutes(15)));
        Assert.Equal("1 h 30 min", TransitionText.FormatAxis(TimeSpan.FromMinutes(90)));
    }
}
