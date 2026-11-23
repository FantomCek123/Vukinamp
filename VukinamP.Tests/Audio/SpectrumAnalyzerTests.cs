using VukinamP.Audio.Visualization;

namespace VukinamP.Tests.Audio;

public sealed class SpectrumAnalyzerTests
{
    private const int Rate = 48_000;
    private const int Bands = 19;

    [Fact]
    public void Silence_GivesAllZeros()
    {
        var bands = Analyze(new float[SpectrumAnalyzer.FftSize]);

        Assert.All(bands, level => Assert.Equal(0f, level));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1_000)]
    [InlineData(8_000)]
    public void Sine_LightsItsOwnBandMost(double frequency)
    {
        var bands = Analyze(Sine(frequency, 0.5));

        var loudest = Array.IndexOf(bands, bands.Max());
        Assert.Equal(ExpectedBand(frequency), loudest);
        Assert.True(bands[loudest] > 0.8f, $"Opseg sinusa je samo {bands[loudest]}.");
    }

    [Fact]
    public void FullScaleSine_FillsItsBand()
    {
        var bands = Analyze(Sine(1_000, 1));

        Assert.Equal(1f, bands[ExpectedBand(1_000)]);
    }

    // 20 dB tišiji sinus je niži za polovinu visine (opseg prikaza je 40 dB).
    [Fact]
    public void Level_IsLinearInDecibels()
    {
        var louder = Analyze(Sine(1_000, Math.Pow(10, -20 / 20.0)))[ExpectedBand(1_000)];
        var quieter = Analyze(Sine(1_000, Math.Pow(10, -40 / 20.0)))[ExpectedBand(1_000)];

        Assert.Equal(40, SpectrumAnalyzer.DynamicRangeDecibels);
        Assert.InRange(louder - quieter, 0.47f, 0.53f);
    }

    [Fact]
    public void LowSampleRate_StaysWithinNyquist()
    {
        var analyzer = new SpectrumAnalyzer(8_000);
        var bands = new float[Bands];

        analyzer.Analyze(Sine(1_000, 0.5, 8_000), bands);

        Assert.All(bands, level => Assert.InRange(level, 0f, 1f));
        Assert.True(bands.Max() > 0.8f);
    }

    [Fact]
    public void WrongWindow_Throws()
    {
        var analyzer = new SpectrumAnalyzer(Rate);

        Assert.Throws<ArgumentException>(() => analyzer.Analyze(new float[100], new float[Bands]));
    }

    internal static int ExpectedBand(double frequency, int bands = Bands) =>
        (int)Math.Floor(bands * Math.Log(frequency / SpectrumAnalyzer.MinFrequency)
            / Math.Log(SpectrumAnalyzer.MaxFrequency / SpectrumAnalyzer.MinFrequency));

    private static float[] Analyze(float[] samples)
    {
        var bands = new float[Bands];
        new SpectrumAnalyzer(Rate).Analyze(samples, bands);
        return bands;
    }

    private static float[] Sine(double frequency, double amplitude, int rate = Rate)
    {
        var samples = new float[SpectrumAnalyzer.FftSize];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (float)(amplitude * Math.Sin(2 * Math.PI * frequency * i / rate));
        }

        return samples;
    }
}
