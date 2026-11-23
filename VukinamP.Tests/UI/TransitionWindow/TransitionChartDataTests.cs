using VukinamP.Playback.Transitions;
using VukinamP.UI.TransitionWindow;

namespace VukinamP.Tests.UI.TransitionWindow;

public sealed class TransitionChartDataTests
{
    private const double Tolerance = 1e-9;

    [Fact]
    public void Sample_EverySampleSumsToOne_FromFirstToLastPlaylist()
    {
        var samples = TransitionChartData.Sample(TransitionSchedule.Default, playlistCount: 3, sampleCount: 121);

        Assert.Equal(121, samples.Count);
        Assert.All(samples, weights =>
        {
            Assert.Equal(3, weights.Count);
            Assert.Equal(1, weights.Sum(), Tolerance);
        });
        Assert.Equal(1, samples[0][0], Tolerance);
        Assert.Equal(1, samples[60][1], Tolerance);
        Assert.Equal(1, samples[^1][2], Tolerance);
    }

    [Fact]
    public void Sample_MatchesScheduleAtSampleTimes()
    {
        var schedule = TransitionSchedule.Default with { Duration = TimeSpan.FromMinutes(40), Options = new TransitionCurveOptions { Sharpness = 90 } };

        var samples = TransitionChartData.Sample(schedule, playlistCount: 2, sampleCount: 5);

        var expected = schedule.GetWeights(TimeSpan.FromMinutes(10), 2);
        Assert.Equal(expected[0], samples[1][0], Tolerance);
        Assert.Equal(expected[1], samples[1][1], Tolerance);
    }

    [Fact]
    public void Sample_NoPlaylists_IsEmpty() =>
        Assert.Empty(TransitionChartData.Sample(TransitionSchedule.Default, playlistCount: 0, sampleCount: 10));

    [Fact]
    public void Sample_TooFewSamples_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TransitionChartData.Sample(TransitionSchedule.Default, 2, sampleCount: 1));

    [Fact]
    public void GetPeakFractions_AreEvenlySpaced()
    {
        Assert.Equal([0, 0.5, 1], TransitionChartData.GetPeakFractions(TransitionSchedule.Default, 3));
        Assert.Equal([0.0], TransitionChartData.GetPeakFractions(TransitionSchedule.Default, 1));
        Assert.Empty(TransitionChartData.GetPeakFractions(TransitionSchedule.Default, 0));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(15, 0.25)]
    [InlineData(60, 1)]
    [InlineData(200, 1)]
    [InlineData(-1, 0)]
    public void GetFraction_IsClampedToDuration(int minutes, double expected) =>
        Assert.Equal(expected, TransitionChartData.GetFraction(TimeSpan.FromMinutes(minutes), TimeSpan.FromMinutes(60)), Tolerance);
}
