using VukinamP.Playback.Transitions;

namespace VukinamP.Tests.Playback;

public sealed class TransitionScheduleTests
{
    private const double Tolerance = 1e-9;
    private const int ThreePlaylists = 3;

    private static readonly TimeSpan Hour = TimeSpan.FromMinutes(60);

    private static TimeSpan Minutes(double value) => TimeSpan.FromMinutes(value);

    private static TransitionSchedule WithSharpness(int sharpness) =>
        TransitionSchedule.Default with { Options = new TransitionCurveOptions { Sharpness = sharpness } };

    [Fact]
    public void Default_IsCosineCurveSixtyMinutesDefaultOptions()
    {
        var schedule = TransitionSchedule.Default;

        Assert.Same(CosineTransitionCurve.Instance, schedule.Curve);
        Assert.Equal(Hour, schedule.Duration);
        Assert.Equal(TransitionSchedule.DefaultDuration, schedule.Duration);
        Assert.Equal(TransitionCurveOptions.Default, schedule.Options);
    }

    [Fact]
    public void InvalidValues_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TransitionSchedule { Duration = TimeSpan.FromTicks(-1) });
        Assert.Throws<ArgumentNullException>(() => new TransitionSchedule { Curve = null! });
        Assert.Throws<ArgumentNullException>(() => new TransitionSchedule { Options = null! });
    }

    [Fact]
    public void GetWeights_UsesCurveDurationAndOptions()
    {
        var schedule = WithSharpness(100) with { Duration = Minutes(120) };
        var elapsed = Minutes(40);

        var expected = CosineTransitionCurve.Instance.GetWeights(elapsed, Minutes(120), ThreePlaylists, schedule.Options);
        var actual = schedule.GetWeights(elapsed, ThreePlaylists);

        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i], actual[i], Tolerance);
        }
    }

    [Fact]
    public void IsComplete_TrueFromDurationOnwards()
    {
        var schedule = TransitionSchedule.Default;

        Assert.False(schedule.IsComplete(Minutes(59.9)));
        Assert.True(schedule.IsComplete(Hour));
        Assert.True(schedule.IsComplete(Hour * 2));
    }

    [Fact]
    public void GetCurrentPlaylistIndex_EmptySet_IsNull()
    {
        Assert.Null(TransitionSchedule.Default.GetCurrentPlaylistIndex(Minutes(10), 0));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(14, 0)]
    [InlineData(15, 0)]
    [InlineData(16, 1)]
    [InlineData(30, 1)]
    [InlineData(45, 1)]
    [InlineData(46, 2)]
    [InlineData(60, 2)]
    [InlineData(500, 2)]
    public void GetCurrentPlaylistIndex_IsMostWeightedPlaylist_TieGoesToEarlier(double minutes, int expected)
    {
        Assert.Equal(expected, TransitionSchedule.Default.GetCurrentPlaylistIndex(Minutes(minutes), ThreePlaylists));
    }

    [Fact]
    public void GetNextPlaylistPeak_EmptyOrSinglePlaylist_IsNull()
    {
        Assert.Null(TransitionSchedule.Default.GetNextPlaylistPeak(TimeSpan.Zero, 0));
        Assert.Null(TransitionSchedule.Default.GetNextPlaylistPeak(TimeSpan.Zero, 1));
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(15, 30)]
    [InlineData(16, 60)]
    [InlineData(30, 60)]
    public void GetNextPlaylistPeak_ReturnsPeakAfterCurrentPlaylist(double minutes, double expected)
    {
        Assert.Equal(Minutes(expected), TransitionSchedule.Default.GetNextPlaylistPeak(Minutes(minutes), ThreePlaylists));
    }

    [Fact]
    public void GetNextPlaylistPeak_OnLastPlaylist_IsNull()
    {
        Assert.Null(TransitionSchedule.Default.GetNextPlaylistPeak(Minutes(50), ThreePlaylists));
        Assert.Null(TransitionSchedule.Default.GetNextPlaylistPeak(Hour * 2, ThreePlaylists));
    }

    [Fact]
    public void GetNextPlaylistPeak_HighSharpness_SkipsAudiblyToFollowingPlaylist()
    {
        // Kod velike naglosti B skoro potpuno dominira već u 20. minutu, pa skok ide na C, a ne na vrh B.
        var schedule = WithSharpness(TransitionCurveOptions.MaxSharpness);

        Assert.True(schedule.GetWeights(Minutes(20), ThreePlaylists)[1] > 0.9);
        Assert.Equal(Hour, schedule.GetNextPlaylistPeak(Minutes(20), ThreePlaylists));
    }

    [Fact]
    public void GetNextPlaylistPeak_ZeroDuration_IsNull()
    {
        var schedule = TransitionSchedule.Default with { Duration = TimeSpan.Zero };

        Assert.Null(schedule.GetNextPlaylistPeak(TimeSpan.Zero, ThreePlaylists));
    }

    [Fact]
    public void GetNextPlaylistPeak_NeverMovesBackward_WithCustomCurve()
    {
        // Kriva čiji vrh sledeće plejliste nije posle trenutnog vremena: skok preskače na prvi vrh koji jeste.
        var schedule = TransitionSchedule.Default with { Curve = new StubCurve() };

        Assert.Equal(Minutes(50), schedule.GetNextPlaylistPeak(Minutes(20), ThreePlaylists));
    }

    /// <summary>Uvek A dominira; vrh B je u 10. minutu (pre trenutnog vremena), vrh C u 50.</summary>
    private sealed class StubCurve : ITransitionCurve
    {
        public IReadOnlyList<double> GetWeights(TimeSpan elapsed, TimeSpan duration, int playlistCount, TransitionCurveOptions options)
        {
            var weights = new double[playlistCount];
            weights[0] = 1;
            return weights;
        }

        public TimeSpan GetPeakTime(int playlistIndex, TimeSpan duration, int playlistCount) => playlistIndex switch
        {
            0 => TimeSpan.Zero,
            1 => TimeSpan.FromMinutes(10),
            _ => TimeSpan.FromMinutes(50),
        };
    }
}
