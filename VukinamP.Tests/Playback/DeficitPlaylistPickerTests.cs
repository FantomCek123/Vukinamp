using VukinamP.Core.Playlists;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Transitions;

namespace VukinamP.Tests.Playback;

public sealed class DeficitPlaylistPickerTests
{
    private const double Tolerance = 1e-9;

    // Deficit metod drži odstupanje od očekivanog broja izbora ispod jednog izbora (uz stalne težine).
    private const double ConstantWeightsMaxDeviation = 1.0;

    // Uz težine koje se menjaju (tranzicija) odstupanje sme da bude malo veće, ali ostaje ograničeno.
    private const double TransitionMaxDeviation = 1.5;

    private static readonly DeficitPlaylistPicker Picker = DeficitPlaylistPicker.Instance;

    private static PlaylistId[] Ids(int count) => Enumerable.Range(0, count).Select(_ => PlaylistId.New()).ToArray();

    private static PlaylistCandidate[] Candidates(PlaylistId[] ids, double[] weights, bool[]? available = null) =>
        ids.Select((id, i) => new PlaylistCandidate(id, weights[i], available?[i] ?? true)).ToArray();

    /// <summary>Pokreće <paramref name="picks"/> uzastopnih izbora i vraća indekse izabranih plejlisti.</summary>
    private static List<int> RunPicks(PlaylistCandidate[] candidates, int picks, ref PlaylistCredits credits)
    {
        var result = new List<int>(picks);
        for (var i = 0; i < picks; i++)
        {
            var pick = Picker.Pick(candidates, credits);
            result.Add(pick.SelectedIndex);
            credits = pick.Credits;
        }

        return result;
    }

    private static List<int> RunPicks(PlaylistCandidate[] candidates, int picks)
    {
        var credits = PlaylistCredits.Empty;
        return RunPicks(candidates, picks, ref credits);
    }

    [Fact]
    public void NoCandidates_ReturnsNothing()
    {
        var result = Picker.Pick([], PlaylistCredits.Empty);

        Assert.Equal(PlaylistPickKind.None, result.Kind);
        Assert.False(result.HasSelection);
        Assert.Null(result.SelectedId);
        Assert.Equal(PlaylistPickResult.NoIndex, result.SelectedIndex);
        Assert.Equal(0, result.Credits.Count);
    }

    [Fact]
    public void SinglePlaylist_AlwaysSelected_CreditStaysZero()
    {
        var ids = Ids(1);
        var credits = PlaylistCredits.Empty;

        var picks = RunPicks(Candidates(ids, [1.0]), 5, ref credits);

        Assert.All(picks, index => Assert.Equal(0, index));
        Assert.Equal(0.0, credits.GetCredit(ids[0]), Tolerance);
    }

    [Fact]
    public void EqualWeights_Alternate_EarlierPlaylistWinsTie()
    {
        var picks = RunPicks(Candidates(Ids(2), [0.5, 0.5]), 6);

        Assert.Equal([0, 1, 0, 1, 0, 1], picks);
    }

    [Fact]
    public void Result_ReportsSelectedIdAndWeightedKind()
    {
        var ids = Ids(2);

        var result = Picker.Pick(Candidates(ids, [0.2, 0.8]), PlaylistCredits.Empty);

        Assert.Equal(PlaylistPickKind.Weighted, result.Kind);
        Assert.Equal(1, result.SelectedIndex);
        Assert.Equal(ids[1], result.SelectedId);
    }

    [Theory]
    [InlineData(0.75, 0.25, 4)]
    [InlineData(0.7, 0.3, 10)]
    [InlineData(0.9, 0.1, 10)]
    [InlineData(0.6, 0.4, 5)]
    public void ConstantWeights_ExactCountsOverFullPeriod(double weightA, double weightB, int period)
    {
        var picks = RunPicks(Candidates(Ids(2), [weightA, weightB]), period);

        Assert.Equal((int)Math.Round(weightA * period), picks.Count(index => index == 0));
        Assert.Equal((int)Math.Round(weightB * period), picks.Count(index => index == 1));
    }

    [Theory]
    [InlineData(new[] { 0.75, 0.25 })]
    [InlineData(new[] { 0.5, 0.3, 0.2 })]
    [InlineData(new[] { 0.61, 0.39 })]
    [InlineData(new[] { 0.01, 0.99 })]
    public void ConstantWeights_CountsTrackWeightsAfterEveryPick(double[] weights)
    {
        const int pickCount = 500;
        var picks = RunPicks(Candidates(Ids(weights.Length), weights), pickCount);
        var counts = new int[weights.Length];

        for (var n = 1; n <= pickCount; n++)
        {
            counts[picks[n - 1]]++;
            for (var i = 0; i < weights.Length; i++)
            {
                Assert.True(
                    Math.Abs(counts[i] - weights[i] * n) < ConstantWeightsMaxDeviation,
                    $"Posle {n} izbora plejlista {i} ima {counts[i]} izbora, očekivano {weights[i] * n}.");
            }
        }
    }

    [Fact]
    public void ConstantWeights_CreditsSumStaysZero()
    {
        var ids = Ids(3);
        var credits = PlaylistCredits.Empty;

        RunPicks(Candidates(ids, [0.5, 0.3, 0.2]), 137, ref credits);

        Assert.Equal(0.0, credits.Values.Values.Sum(), Tolerance);
    }

    [Fact]
    public void UnavailablePlaylist_IsSkipped_WeightRedistributedProportionally()
    {
        var candidates = Candidates(Ids(3), [0.5, 0.3, 0.2], [false, true, true]);

        var picks = RunPicks(candidates, 10);

        Assert.DoesNotContain(0, picks);
        Assert.Equal(6, picks.Count(index => index == 1));
        Assert.Equal(4, picks.Count(index => index == 2));
    }

    [Fact]
    public void UnavailablePlaylist_OtherActiveGetsAllWeight()
    {
        var candidates = Candidates(Ids(2), [0.8, 0.2], [false, true]);

        var picks = RunPicks(candidates, 5);

        Assert.All(picks, index => Assert.Equal(1, index));
    }

    [Fact]
    public void ZeroWeightPlaylist_NeverSelected_EvenWithLargeStaleCredit()
    {
        var ids = Ids(2);
        var stale = new PlaylistCredits([new(ids[0], 5.0)]);

        var result = Picker.Pick(Candidates(ids, [0.0, 1.0]), stale);

        Assert.Equal(1, result.SelectedIndex);
    }

    [Fact]
    public void Credits_KeptOnlyForParticipatingPlaylists()
    {
        var ids = Ids(4);
        var removed = PlaylistId.New();
        var initial = new PlaylistCredits(
        [
            new(ids[0], 0.4),
            new(ids[1], -0.3),
            new(ids[2], 0.2),
            new(ids[3], 0.7),
            new(removed, 0.9),
        ]);

        // P0 bez težine, P1 i P2 učestvuju, P3 ima težinu ali je iscrpljena, "removed" više nije u skupu.
        var candidates = Candidates(ids, [0.0, 0.5, 0.25, 0.25], [true, true, true, false]);

        var result = Picker.Pick(candidates, initial);

        Assert.Equal([ids[1], ids[2]], result.Credits.Values.Keys.OrderBy(id => Array.IndexOf(ids, id)));
    }

    [Fact]
    public void Credits_AddNormalizedWeight_AndSelectedLosesOne()
    {
        var ids = Ids(3);
        var initial = new PlaylistCredits([new(ids[1], 0.1), new(ids[2], -0.1)]);

        // P0 je iscrpljena: P1 i P2 dele ukupnu težinu 1 u odnosu 0.3 : 0.1 = 0.75 : 0.25.
        var candidates = Candidates(ids, [0.6, 0.3, 0.1], [false, true, true]);

        var result = Picker.Pick(candidates, initial);

        Assert.Equal(1, result.SelectedIndex);
        Assert.Equal(0.1 + 0.75 - 1.0, result.Credits.GetCredit(ids[1]), Tolerance);
        Assert.Equal(-0.1 + 0.25, result.Credits.GetCredit(ids[2]), Tolerance);
    }

    [Fact]
    public void WeightsNotSummingToOne_AreNormalized()
    {
        var picks = RunPicks(Candidates(Ids(2), [3.0, 1.0]), 8);

        Assert.Equal(6, picks.Count(index => index == 0));
        Assert.Equal(2, picks.Count(index => index == 1));
    }

    [Fact]
    public void Fallback_WeightedExhausted_PicksNextLaterPlaylist()
    {
        var ids = Ids(4);
        var candidates = Candidates(ids, [0.5, 0.5, 0.0, 0.0], [false, false, true, true]);

        var result = Picker.Pick(candidates, PlaylistCredits.Empty);

        Assert.Equal(PlaylistPickKind.Fallback, result.Kind);
        Assert.Equal(2, result.SelectedIndex);
        Assert.Equal(ids[2], result.SelectedId);
        Assert.Equal(0, result.Credits.Count);
    }

    [Fact]
    public void Fallback_SkipsUnavailableLaterPlaylists()
    {
        var candidates = Candidates(Ids(4), [1.0, 0.0, 0.0, 0.0], [false, false, false, true]);

        var result = Picker.Pick(candidates, PlaylistCredits.Empty);

        Assert.Equal(3, result.SelectedIndex);
    }

    [Fact]
    public void Fallback_NoLaterPlaylist_PicksNearestEarlier()
    {
        var candidates = Candidates(Ids(4), [0.0, 0.0, 0.0, 1.0], [true, true, false, false]);

        var result = Picker.Pick(candidates, PlaylistCredits.Empty);

        Assert.Equal(PlaylistPickKind.Fallback, result.Kind);
        Assert.Equal(1, result.SelectedIndex);
    }

    [Fact]
    public void Fallback_AllWeightsZero_PicksFirstAvailable()
    {
        var candidates = Candidates(Ids(3), [0.0, 0.0, 0.0], [false, true, true]);

        var result = Picker.Pick(candidates, PlaylistCredits.Empty);

        Assert.Equal(PlaylistPickKind.Fallback, result.Kind);
        Assert.Equal(1, result.SelectedIndex);
    }

    [Fact]
    public void NothingAvailable_ReturnsNothing_AndClearsCredits()
    {
        var ids = Ids(2);
        var initial = new PlaylistCredits([new(ids[0], 0.3)]);

        var result = Picker.Pick(Candidates(ids, [0.5, 0.5], [false, false]), initial);

        Assert.Equal(PlaylistPickKind.None, result.Kind);
        Assert.Null(result.SelectedId);
        Assert.Equal(0, result.Credits.Count);
    }

    [Fact]
    public void Transition_SelectionFollowsCurveWeights()
    {
        // Tri plejliste, sat od 60 min, pesma na svakih 3,5 min: izbor prati integral težina.
        var ids = Ids(3);
        var duration = TimeSpan.FromMinutes(60);
        var songLength = TimeSpan.FromMinutes(3.5);
        var credits = PlaylistCredits.Empty;
        var counts = new int[ids.Length];
        var expected = new double[ids.Length];

        for (var elapsed = TimeSpan.Zero; elapsed <= duration + songLength * 3; elapsed += songLength)
        {
            var weights = CosineTransitionCurve.Instance.GetWeights(elapsed, duration, ids.Length, TransitionCurveOptions.Default);
            var pick = Picker.Pick(Candidates(ids, [.. weights]), credits);
            credits = pick.Credits;

            Assert.True(weights[pick.SelectedIndex] > 0, "Izabrana je plejlista bez težine.");
            counts[pick.SelectedIndex]++;

            for (var i = 0; i < ids.Length; i++)
            {
                expected[i] += weights[i];
                Assert.True(
                    Math.Abs(counts[i] - expected[i]) <= TransitionMaxDeviation,
                    $"U {elapsed} plejlista {i} ima {counts[i]} izbora, očekivano {expected[i]:F2}.");
            }
        }

        Assert.All(counts, count => Assert.True(count > 0));
    }

    [Fact]
    public void Transition_AtStartOnlyFirst_AfterEndOnlyLast()
    {
        var ids = Ids(3);
        var duration = TimeSpan.FromMinutes(60);
        var options = TransitionCurveOptions.Default;

        var atStart = CosineTransitionCurve.Instance.GetWeights(TimeSpan.Zero, duration, ids.Length, options);
        var afterEnd = CosineTransitionCurve.Instance.GetWeights(duration * 2, duration, ids.Length, options);

        Assert.All(RunPicks(Candidates(ids, [.. atStart]), 5), index => Assert.Equal(0, index));
        Assert.All(RunPicks(Candidates(ids, [.. afterEnd]), 5), index => Assert.Equal(2, index));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidWeight_Throws(double weight)
    {
        var candidates = Candidates(Ids(2), [weight, 0.5]);

        Assert.Throws<ArgumentException>(() => Picker.Pick(candidates, PlaylistCredits.Empty));
    }

    [Fact]
    public void DuplicateCandidate_Throws()
    {
        var id = PlaylistId.New();
        PlaylistCandidate[] candidates = [new(id, 0.5, true), new(id, 0.5, true)];

        Assert.Throws<ArgumentException>(() => Picker.Pick(candidates, PlaylistCredits.Empty));
    }

    [Fact]
    public void EmptyCandidateId_Throws()
    {
        PlaylistCandidate[] candidates = [new(default, 1.0, true)];

        Assert.Throws<ArgumentException>(() => Picker.Pick(candidates, PlaylistCredits.Empty));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => Picker.Pick(null!, PlaylistCredits.Empty));
        Assert.Throws<ArgumentNullException>(() => Picker.Pick([], null!));
    }
}
