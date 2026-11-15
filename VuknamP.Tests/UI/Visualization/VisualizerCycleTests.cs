using VuknamP.UI.Visualization;

namespace VuknamP.Tests.UI.Visualization;

public sealed class VisualizerCycleTests
{
    private const int Width = 32;
    private const int Height = 18;
    private static readonly TimeSpan Frame = TimeSpan.FromSeconds(1.0 / 30);

    // Zahtevi korisnika: oko 100 vizualizatora, i to raznih vrsta (fraktali, oblici), ne samo talasi sa tragom.
    [Fact]
    public void Presets_AreHundredOfManyKinds()
    {
        var all = VisualizerPresets.All;

        Assert.Equal(100, all.Count);
        Assert.Equal(VisualizerPresets.Count, all.Count);
        Assert.Equal(all.Count, all.Select(preset => preset.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.True(all.Select(preset => preset.Family).Distinct().Count() >= 12, "Premalo vrsta vizualizatora.");
        Assert.True(all.Count(preset => preset.Family == "Wave") <= 30, "Talasa sa tragom ima previše.");
        Assert.True(all.Count(preset => preset.Family is "Julia" or "Mandelbrot" or "Burning ship" or "IFS" or "Tree") >= 25, "Premalo fraktala.");
        Assert.Equal(VisualizerPresets.WaveCount, VisualizerPresets.Waves.Count);
        Assert.Equal(VisualizerPresets.WaveCount, VisualizerPresets.Waves.Select(Signature).Distinct().Count());
        Assert.All(Enum.GetValues<WaveShape>(), shape => Assert.Contains(VisualizerPresets.Waves, preset => preset.Shape == shape));
        Assert.Equal("Smoke and lightning", all[0].Name);
    }

    [Fact]
    public void Presets_AreSameEveryTime()
    {
        Assert.Same(VisualizerPresets.All, VisualizerPresets.All);
        Assert.Equal("Smoke and lightning", VisualizerPresets.All[0].Name);
        Assert.False(string.IsNullOrWhiteSpace(VisualizerPresets.All[^1].Name));
    }

    // Menja se sam posle 10–30 s, sa prelazom od 4 s.
    [Fact]
    public void ChangesByItselfEveryTenToThirtySeconds()
    {
        for (var seed = 0; seed < 5; seed++)
        {
            var cycle = Create(seed);
            var first = cycle.CurrentIndex;
            Assert.InRange(cycle.TimeUntilChange, VisualizerCycle.MinChangeInterval, VisualizerCycle.MaxChangeInterval);

            var changedAt = RunUntilChange(cycle);
            Assert.InRange(changedAt, VisualizerCycle.MinChangeInterval, VisualizerCycle.MaxChangeInterval + Frame);
            Assert.NotEqual(first, cycle.CurrentIndex);

            // Prelaz traje 4 s, a posle njega novi vizualizator ostaje 10–30 s.
            Run(cycle, VisualizerCycle.TransitionDuration - (Frame * 3));
            Assert.True(cycle.IsChanging);
            Run(cycle, Frame * 4);
            Assert.False(cycle.IsChanging);
            Assert.InRange(cycle.TimeUntilChange, VisualizerCycle.MinChangeInterval - Frame, VisualizerCycle.MaxChangeInterval);
        }
    }

    // Nijedan se ne ponavlja dok se ne prikažu svi.
    [Fact]
    public void ShowsEveryVisualizerBeforeRepeating()
    {
        var presets = VisualizerPresets.All.Take(8).ToArray();
        var cycle = new VisualizerCycle(presets, Width, Height, new Random(11));
        var seen = new List<int> { cycle.CurrentIndex };

        while (seen.Count < presets.Length * 2)
        {
            RunUntilChange(cycle);
            Assert.NotEqual(seen[^1], cycle.CurrentIndex);
            seen.Add(cycle.CurrentIndex);
            Run(cycle, VisualizerCycle.TransitionDuration + Frame);
        }

        // Prvi krug i drugi krug: svaki po jednom.
        Assert.Equal(presets.Length, seen.Take(presets.Length).Distinct().Count());
        Assert.Equal(presets.Length, seen.Skip(presets.Length).Distinct().Count());
    }

    // Za vreme prelaza slika je mešavina starog i novog (nije ni crna ni ista kao stara).
    [Fact]
    public void Transition_BlendsOldAndNewPictures()
    {
        var cycle = Create(seed: 2);
        Run(cycle, cycle.TimeUntilChange - Frame);
        var before = new int[Width * Height];
        cycle.Render(before);

        Run(cycle, VisualizerCycle.TransitionDuration / 2);
        Assert.True(cycle.IsChanging);
        var during = new int[Width * Height];
        cycle.Render(during);

        Assert.Contains(during, pixel => pixel != unchecked((int)0xFF000000));
        Assert.NotEqual(before, during);
    }

    [Fact]
    public void SingleVisualizer_NeverChanges()
    {
        var cycle = new VisualizerCycle([VisualizerPresets.All[0]], Width, Height, new Random(1));

        Run(cycle, TimeSpan.FromMinutes(1));

        Assert.Equal(0, cycle.CurrentIndex);
        Assert.False(cycle.IsChanging);
    }

    private static VisualizerCycle Create(int seed) => new(VisualizerPresets.All, Width, Height, new Random(seed));

    private static (WaveShape, VisualizerSymmetry, float, float, float, float, float, float, string) Signature(VisualizerPreset preset)
    {
        var palette = preset.CreatePalette();
        palette.Prepare(0);
        var colors = string.Join(',', Enumerable.Range(0, 11).Select(i => palette.Get(i / 10f)));
        return (preset.Shape, preset.Symmetry, preset.Decay, preset.RadialZoom, preset.Rotation, preset.Rise, preset.Drift, preset.VerticalZoom, colors);
    }

    // Sličicu po sličicu dok ne počne prelaz; vraća koliko je prošlo.
    private static TimeSpan RunUntilChange(VisualizerCycle cycle)
    {
        var elapsed = TimeSpan.Zero;
        while (!cycle.IsChanging)
        {
            Run(cycle, Frame);
            elapsed += Frame;
            Assert.True(elapsed < TimeSpan.FromMinutes(2), "Vizualizator se ne menja.");
        }

        return elapsed;
    }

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
