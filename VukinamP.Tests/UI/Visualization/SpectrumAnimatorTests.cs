using VukinamP.UI.Settings;
using VukinamP.UI.Visualization;

namespace VukinamP.Tests.UI.Visualization;

public sealed class SpectrumAnimatorTests
{
    private const float BarFalloff = 2f;
    private const float PeakGravity = 4f;
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(50);

    [Fact]
    public void LouderLevel_JumpsUpImmediately()
    {
        var animator = new SpectrumAnimator(2);

        animator.Update([0.8f, 0.3f], Step, BarFalloff, PeakGravity);

        Assert.Equal([0.8f, 0.3f], animator.Bars.ToArray());
        Assert.Equal([0.8f, 0.3f], animator.Peaks.ToArray());
    }

    [Fact]
    public void QuieterLevel_FallsAtFalloffSpeed()
    {
        var animator = new SpectrumAnimator(1);
        animator.Update([0.8f], Step, BarFalloff, PeakGravity);

        animator.Update([0f], Step, BarFalloff, PeakGravity);

        // 2 visine u sekundi × 50 ms = 0,1.
        Assert.Equal(0.7f, animator.Bars[0], 0.0001f);
    }

    [Fact]
    public void Peak_HangsThenFallsFaster_AndNeverBelowBar()
    {
        var animator = new SpectrumAnimator(1);
        animator.Update([1f], Step, BarFalloff, PeakGravity);

        animator.Update([0f], Step, BarFalloff, PeakGravity);
        var firstDrop = 1f - animator.Peaks[0];
        var before = animator.Peaks[0];
        animator.Update([0f], Step, BarFalloff, PeakGravity);
        var secondDrop = before - animator.Peaks[0];

        Assert.True(animator.Peaks[0] > animator.Bars[0]);
        Assert.True(firstDrop < BarFalloff * Step.TotalSeconds, "Vrh u početku pada sporije od stubića.");
        Assert.True(secondDrop > firstDrop, "Vrh pada sve brže.");

        for (var i = 0; i < 40; i++)
        {
            animator.Update([0f], Step, BarFalloff, PeakGravity);
            Assert.True(animator.Peaks[0] >= animator.Bars[0]);
        }

        Assert.True(animator.IsSettled);
    }

    [Fact]
    public void LongPause_MovesOnlyOneMaximumStep()
    {
        var animator = new SpectrumAnimator(1);
        animator.Update([1f], Step, BarFalloff, PeakGravity);

        animator.Update([0f], TimeSpan.FromSeconds(10), BarFalloff, PeakGravity);

        Assert.Equal(0.8f, animator.Bars[0], 0.0001f);
    }

    [Fact]
    public void Levels_AreClampedToZeroAndOne()
    {
        var animator = new SpectrumAnimator(2);

        animator.Update([1.5f, -0.5f], Step, BarFalloff, PeakGravity);

        Assert.Equal([1f, 0f], animator.Bars.ToArray());
    }

    [Fact]
    public void WrongLevelCount_Throws()
    {
        var animator = new SpectrumAnimator(3);

        Assert.Throws<ArgumentException>(() => animator.Update([1f], Step, BarFalloff, PeakGravity));
    }

    [Fact]
    public void FasterFalloff_FallsFaster()
    {
        var speeds = Enum.GetValues<VisualizationFalloff>();

        for (var i = 1; i < speeds.Length; i++)
        {
            Assert.True(SpectrumAnimator.GetBarFalloff(speeds[i]) > SpectrumAnimator.GetBarFalloff(speeds[i - 1]));
            Assert.True(SpectrumAnimator.GetPeakGravity(speeds[i]) > SpectrumAnimator.GetPeakGravity(speeds[i - 1]));
        }
    }
}
