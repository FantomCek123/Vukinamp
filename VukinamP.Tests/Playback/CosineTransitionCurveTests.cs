using VukinamP.Playback.Transitions;

namespace VukinamP.Tests.Playback;

public sealed class CosineTransitionCurveTests
{
    private const double Tolerance = 1e-9;
    private const int SamplesPerTest = 2_000;

    private static readonly TimeSpan Hour = TimeSpan.FromMinutes(60);
    private static readonly CosineTransitionCurve Curve = CosineTransitionCurve.Instance;

    public static TheoryData<int> SharpnessValues => [0, 10, 25, 50, 75, 90, 100];

    public static TheoryData<int, int> CountAndSharpness
    {
        get
        {
            var data = new TheoryData<int, int>();
            foreach (var count in new[] { 1, 2, 3, 4, 7 })
            {
                foreach (var sharpness in new[] { 0, 50, 100 })
                {
                    data.Add(count, sharpness);
                }
            }

            return data;
        }
    }

    private static TransitionCurveOptions Sharpness(int value) => new() { Sharpness = value };

    private static IReadOnlyList<double> Weights(double minutes, int count = 3, int sharpness = TransitionCurveOptions.DefaultSharpness) =>
        Curve.GetWeights(TimeSpan.FromMinutes(minutes), Hour, count, Sharpness(sharpness));

    /// <summary>Udeo plejliste B (druge od dve) u trenutku izraženom kao deo trajanja.</summary>
    private static double Incoming(double fraction, int sharpness) =>
        Curve.GetWeights(Hour * fraction, Hour, 2, Sharpness(sharpness))[1];

    private static void AssertWeights(double[] expected, IReadOnlyList<double> actual)
    {
        Assert.Equal(expected.Length, actual.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], actual[i], Tolerance);
        }
    }

    [Fact]
    public void SpecExample_ThreePlaylistsOneHour()
    {
        AssertWeights([1, 0, 0], Weights(0));
        AssertWeights([0.5, 0.5, 0], Weights(15));
        AssertWeights([0, 1, 0], Weights(30));
        AssertWeights([0, 0.5, 0.5], Weights(45));
        AssertWeights([0, 0, 1], Weights(60));
        AssertWeights([0, 0, 1], Weights(90));
    }

    [Fact]
    public void DefaultSharpness_IsPureCosine()
    {
        var expected = (1 - Math.Cos(Math.PI / 4)) / 2;

        var weights = Weights(7.5);

        Assert.Equal(1 - expected, weights[0], Tolerance);
        Assert.Equal(expected, weights[1], Tolerance);
    }

    [Theory]
    [MemberData(nameof(CountAndSharpness))]
    public void Weights_AlwaysSumToOneAndStayInRange(int count, int sharpness)
    {
        for (var i = 0; i <= SamplesPerTest; i++)
        {
            var weights = Curve.GetWeights(Hour * i / SamplesPerTest * 1.1, Hour, count, Sharpness(sharpness));

            Assert.Equal(count, weights.Count);
            Assert.Equal(1.0, weights.Sum(), Tolerance);
            Assert.All(weights, weight => Assert.InRange(weight, 0.0, 1.0));
        }
    }

    [Theory]
    [MemberData(nameof(CountAndSharpness))]
    public void Weights_AtMostTwoAdjacentPlaylistsActive(int count, int sharpness)
    {
        for (var i = 0; i <= SamplesPerTest; i++)
        {
            var weights = Curve.GetWeights(Hour * i / SamplesPerTest, Hour, count, Sharpness(sharpness));

            var active = Enumerable.Range(0, count).Where(index => weights[index] > 0).ToArray();

            Assert.InRange(active.Length, 1, 2);
            if (active.Length == 2)
            {
                Assert.Equal(active[0] + 1, active[1]);
            }
        }
    }

    [Theory]
    [MemberData(nameof(SharpnessValues))]
    public void Peaks_AreFullWeightForAnySharpness(int sharpness)
    {
        const int count = 4;

        for (var index = 0; index < count; index++)
        {
            var peak = Curve.GetPeakTime(index, Hour, count);
            var weights = Curve.GetWeights(peak, Hour, count, Sharpness(sharpness));

            Assert.Equal(1.0, weights[index], Tolerance);
        }
    }

    [Theory]
    [MemberData(nameof(SharpnessValues))]
    public void SegmentMidpoint_IsHalfAndHalfForAnySharpness(int sharpness)
    {
        Assert.Equal(0.5, Incoming(0.5, sharpness), Tolerance);
    }

    [Theory]
    [MemberData(nameof(SharpnessValues))]
    public void Transition_IsMonotonicAndHasNoJumps(int sharpness)
    {
        // Najveći nagib (naglost 100, eksponent 6) je π/2 · 6 ≈ 9.4 po segmentu, pa je 15 po segmentu siguran prag.
        const double maxStepChange = 15.0 / SamplesPerTest;

        var previous = Incoming(0, sharpness);
        for (var i = 1; i <= SamplesPerTest; i++)
        {
            var current = Incoming((double)i / SamplesPerTest, sharpness);

            Assert.True(current >= previous - Tolerance, $"Udeo pada na koraku {i}.");
            Assert.True(current - previous <= maxStepChange, $"Skok na koraku {i}: {current - previous}.");
            previous = current;
        }
    }

    [Fact]
    public void Weights_AreContinuousAcrossPeaks()
    {
        // Oko vrha B (30 min) udeo B mora da bude blizu 1 sa obe strane, bez skoka.
        var epsilon = TimeSpan.FromMilliseconds(1);
        var peak = TimeSpan.FromMinutes(30);

        foreach (var sharpness in new[] { 0, 50, 100 })
        {
            var before = Curve.GetWeights(peak - epsilon, Hour, 3, Sharpness(sharpness));
            var after = Curve.GetWeights(peak + epsilon, Hour, 3, Sharpness(sharpness));

            Assert.Equal(1.0, before[1], 1e-6);
            Assert.Equal(1.0, after[1], 1e-6);
        }
    }

    [Fact]
    public void HigherSharpness_MakesTransitionSteeper()
    {
        var sharpnessLevels = new[] { 0, 25, 50, 75, 100 };

        var maxSlopes = sharpnessLevels.Select(MaxSlope).ToArray();

        for (var i = 1; i < maxSlopes.Length; i++)
        {
            Assert.True(maxSlopes[i] > maxSlopes[i - 1],
                $"Nagib za naglost {sharpnessLevels[i]} ({maxSlopes[i]}) nije veći od nagiba za {sharpnessLevels[i - 1]} ({maxSlopes[i - 1]}).");
        }
    }

    [Fact]
    public void HigherSharpness_KeepsDominantPlaylistLonger()
    {
        // Na četvrtini segmenta: što je veća naglost, to je veći udeo plejliste koja odlazi.
        var sharpnessLevels = new[] { 0, 25, 50, 75, 100 };

        var outgoing = sharpnessLevels.Select(sharpness => 1 - Incoming(0.25, sharpness)).ToArray();

        for (var i = 1; i < outgoing.Length; i++)
        {
            Assert.True(outgoing[i] > outgoing[i - 1]);
        }

        Assert.True(outgoing[^1] > 0.99, "Pri najvećoj naglosti plejlista treba da dominira skoro do granice.");
    }

    [Fact]
    public void LowerSharpness_MakesOverlapLonger()
    {
        // Preklapanje = deo segmenta u kome obe plejliste imaju bar 10%.
        const double significant = 0.1;

        double Overlap(int sharpness) =>
            Enumerable.Range(0, SamplesPerTest + 1)
                .Select(i => Incoming((double)i / SamplesPerTest, sharpness))
                .Count(incoming => incoming >= significant && incoming <= 1 - significant) / (double)SamplesPerTest;

        Assert.True(Overlap(0) > Overlap(50));
        Assert.True(Overlap(50) > Overlap(100));
    }

    [Fact]
    public void ZeroPlaylists_ReturnsEmpty()
    {
        Assert.Empty(Curve.GetWeights(TimeSpan.FromMinutes(5), Hour, 0, TransitionCurveOptions.Default));
    }

    [Fact]
    public void SinglePlaylist_IsAlwaysFull()
    {
        AssertWeights([1], Weights(0, count: 1));
        AssertWeights([1], Weights(25, count: 1));
        AssertWeights([1], Weights(120, count: 1));
    }

    [Fact]
    public void ZeroDuration_LastPlaylistIsFull()
    {
        AssertWeights([0, 0, 1], Curve.GetWeights(TimeSpan.Zero, TimeSpan.Zero, 3, TransitionCurveOptions.Default));
        AssertWeights([0, 0, 1], Curve.GetWeights(TimeSpan.FromMinutes(-1), TimeSpan.Zero, 3, TransitionCurveOptions.Default));
    }

    [Fact]
    public void NegativeElapsed_IsTreatedAsStart()
    {
        AssertWeights([1, 0, 0], Weights(-10));
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Curve.GetWeights(TimeSpan.Zero, Hour, -1, TransitionCurveOptions.Default));
        Assert.Throws<ArgumentOutOfRangeException>(() => Curve.GetWeights(TimeSpan.Zero, TimeSpan.FromMinutes(-1), 2, TransitionCurveOptions.Default));
        Assert.Throws<ArgumentNullException>(() => Curve.GetWeights(TimeSpan.Zero, Hour, 2, null!));
    }

    [Fact]
    public void GetPeakTime_PeaksAreEvenlySpaced()
    {
        Assert.Equal(TimeSpan.Zero, Curve.GetPeakTime(0, Hour, 3));
        Assert.Equal(TimeSpan.FromMinutes(30), Curve.GetPeakTime(1, Hour, 3));
        Assert.Equal(Hour, Curve.GetPeakTime(2, Hour, 3));

        Assert.Equal(TimeSpan.FromMinutes(20), Curve.GetPeakTime(1, Hour, 4));
    }

    [Fact]
    public void GetPeakTime_SinglePlaylist_IsStart()
    {
        Assert.Equal(TimeSpan.Zero, Curve.GetPeakTime(0, Hour, 1));
    }

    [Fact]
    public void GetPeakTime_InvalidIndex_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Curve.GetPeakTime(-1, Hour, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => Curve.GetPeakTime(3, Hour, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => Curve.GetPeakTime(0, Hour, 0));
    }

    private static double MaxSlope(int sharpness)
    {
        var maxSlope = 0.0;
        var previous = Incoming(0, sharpness);

        for (var i = 1; i <= SamplesPerTest; i++)
        {
            var current = Incoming((double)i / SamplesPerTest, sharpness);
            maxSlope = Math.Max(maxSlope, (current - previous) * SamplesPerTest);
            previous = current;
        }

        return maxSlope;
    }
}
