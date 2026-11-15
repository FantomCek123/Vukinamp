using VuknamP.UI.Settings;
using VuknamP.UI.Visualization;

namespace VuknamP.Tests.UI.Visualization;

public sealed class VisualizerCycleTests
{
    private const int Width = 32;
    private const int Height = 18;
    private static readonly TimeSpan Frame = TimeSpan.FromSeconds(1.0 / 30);

    [Fact]
    public void Start_ShowsChosenVisualizerWithItsName()
    {
        var cycle = Create(start: 2);

        Assert.Equal(VisualizerPresets.All[2], cycle.Current);
        Assert.Equal(VisualizerPresets.All[2].Name, cycle.Caption);
        Assert.False(cycle.IsChanging);
    }

    [Fact]
    public void Caption_DisappearsAfterAFewSeconds()
    {
        var cycle = Create();

        Run(cycle, VisualizerCycle.CaptionDuration + Frame);

        Assert.Null(cycle.Caption);
        cycle.ShowCaption();
        Assert.NotNull(cycle.Caption);
    }

    [Fact]
    public void NextAndPrevious_WrapAround_AndBlendForTwoSeconds()
    {
        var cycle = Create(start: VisualizerPresets.All.Count - 1);

        cycle.Next();
        Assert.Equal(0, cycle.CurrentIndex);
        Assert.True(cycle.IsChanging);
        Assert.Equal(VisualizerPresets.All[0].Name, cycle.Caption);

        Run(cycle, VisualizerCycle.TransitionDuration + Frame);
        Assert.False(cycle.IsChanging);

        cycle.Previous();
        Assert.Equal(VisualizerPresets.All.Count - 1, cycle.CurrentIndex);
    }

    [Fact]
    public void SelectingCurrent_DoesNothing_AndNewChoiceDuringBlendWins()
    {
        var cycle = Create(start: 1);

        cycle.Select(1);
        Assert.False(cycle.IsChanging);

        cycle.Select(3);
        cycle.Select(5);
        Run(cycle, VisualizerCycle.TransitionDuration + Frame);

        Assert.Equal(5, cycle.CurrentIndex);
    }

    [Fact]
    public void AutoChange_PicksAnotherVisualizerAfterInterval()
    {
        var cycle = Create(start: 0);
        cycle.AutoChangeInterval = TimeSpan.FromSeconds(15);

        Run(cycle, TimeSpan.FromSeconds(14));
        Assert.Equal(0, cycle.CurrentIndex);

        Run(cycle, TimeSpan.FromSeconds(1.1));
        Assert.NotEqual(0, cycle.CurrentIndex);
        Assert.True(cycle.IsChanging);
    }

    [Fact]
    public void WithoutAutoChange_StaysOnSameVisualizer()
    {
        var cycle = Create(start: 4);

        Run(cycle, TimeSpan.FromMinutes(2));

        Assert.Equal(4, cycle.CurrentIndex);
    }

    // Za vreme prelaza slika je mešavina starog i novog (nije ni crna ni ista kao stara).
    [Fact]
    public void Blend_MixesOldAndNewPictures()
    {
        var cycle = Create(start: 0);
        Run(cycle, TimeSpan.FromSeconds(1));
        var before = new int[Width * Height];
        cycle.Render(before);

        cycle.Select(VisualizerPresets.IndexOf(VisualizerKind.SunRing));
        Run(cycle, TimeSpan.FromSeconds(1));
        var during = new int[Width * Height];
        cycle.Render(during);

        Assert.Contains(during, pixel => pixel != unchecked((int)0xFF000000));
        Assert.NotEqual(before, during);
    }

    [Fact]
    public void AutoChangeSetting_GivesIntervals()
    {
        Assert.Null(VisualizerAutoChangeSetting.ToInterval(VisualizerAutoChange.Off));
        Assert.Equal(TimeSpan.FromSeconds(15), VisualizerAutoChangeSetting.ToInterval(VisualizerAutoChange.Every15Seconds));
        Assert.Equal(TimeSpan.FromSeconds(30), VisualizerAutoChangeSetting.ToInterval(VisualizerAutoChange.Every30Seconds));
        Assert.Equal(TimeSpan.FromMinutes(1), VisualizerAutoChangeSetting.ToInterval(VisualizerAutoChange.EveryMinute));
        Assert.Equal(VisualizerAutoChange.Every30Seconds, VisualizerAutoChangeSetting.Instance.DefaultValue);
        Assert.Equal(VisualizerPresets.All.Count, VisualizerSetting.Instance.Choices.Count);
        Assert.Equal(Enum.GetValues<VisualizerKind>().Length, VisualizerPresets.All.Count);
    }

    private static VisualizerCycle Create(int start = 0) =>
        new(VisualizerPresets.All, start, Width, Height, new Random(3));

    private static void Run(VisualizerCycle cycle, TimeSpan duration)
    {
        var wave = Enumerable.Range(0, Width).Select(i => MathF.Sin(i / 2f) * 0.5f).ToArray();
        var spectrum = Enumerable.Repeat(0.5f, 48).ToArray();
        for (var elapsed = TimeSpan.Zero; elapsed < duration; elapsed += Frame)
        {
            cycle.Step(wave, spectrum, bass: 0.4f, Frame);
        }
    }
}
