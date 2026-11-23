using VukinamP.Audio.Conversion;

namespace VukinamP.Tests.Audio;

public sealed class ResamplingSampleProviderTests
{
    private const int CdRate = 44_100;
    private const int MixRate = 48_000;
    private const int HighRate = 96_000;
    private const int Channels = 2;
    private const double Amplitude = 0.5;
    private const int ReadChunk = 4_096;

    // Početak i kraj nose prelazne pojave filtera, pa se mere samo uzorci između.
    private const int EdgeFrames = 512;

    // Sinc filter mora da zadrži ton u celom čujnom opsegu skoro nepromenjen.
    private const double MaxAmplitudeErrorDecibels = 0.2;

    // Kašnjenje sinc filtera (pola prozora) može da odnese nekoliko desetina okvira na kraju.
    private const int FrameCountTolerance = 64;

    // Ton iznad nove granice frekvencije mora da bude prigušen bar 40 dB.
    private const double MinAliasRejectionDecibels = 40;

    [Theory]
    [InlineData(1_000)]
    [InlineData(10_000)]
    [InlineData(15_000)]
    public void Read_Upsample_PreservesToneAmplitude(double frequency)
    {
        var output = Resample(CdRate, MixRate, frequency);

        Assert.InRange(AmplitudeErrorDecibels(output), -MaxAmplitudeErrorDecibels, MaxAmplitudeErrorDecibels);
    }

    [Fact]
    public void Read_Upsample_ProducesFramesInRatio()
    {
        var output = Resample(CdRate, MixRate, 1_000);

        Assert.InRange(output.Length / Channels, MixRate - FrameCountTolerance, MixRate);
    }

    [Fact]
    public void Read_Upsample_KeepsFrequency()
    {
        const double Frequency = 1_000;
        var output = Resample(CdRate, MixRate, Frequency);

        // Prolasci kroz nulu naviše u levom kanalu: jedan po periodi.
        var crossings = 0;
        for (var frame = 1; frame < output.Length / Channels; frame++)
        {
            if (output[(frame - 1) * Channels] < 0 && output[frame * Channels] >= 0)
            {
                crossings++;
            }
        }

        Assert.InRange(crossings, Frequency - 2, Frequency + 1);
    }

    [Fact]
    public void Read_Downsample_PreservesAudibleTone()
    {
        var output = Resample(HighRate, MixRate, 1_000);

        Assert.InRange(AmplitudeErrorDecibels(output), -MaxAmplitudeErrorDecibels, MaxAmplitudeErrorDecibels);
    }

    [Fact]
    public void Read_Downsample_RemovesFrequenciesAboveNewNyquist()
    {
        // 30 kHz ne postoji na 48 kHz; bez filtera bi se čuo kao 18 kHz.
        var output = Resample(HighRate, MixRate, 30_000);

        Assert.True(AmplitudeErrorDecibels(output) < -MinAliasRejectionDecibels);
    }

    [Fact]
    public void Read_KeepsChannelCountAndReportsNewRate()
    {
        var source = ArraySampleProvider.Sine(CdRate, Channels, CdRate, 1_000, Amplitude);
        var resampler = new ResamplingSampleProvider(source, MixRate);

        Assert.Equal(MixRate, resampler.WaveFormat.SampleRate);
        Assert.Equal(Channels, resampler.WaveFormat.Channels);
    }

    private static float[] Resample(int fromRate, int toRate, double frequency)
    {
        // Jedna sekunda signala.
        var source = ArraySampleProvider.Sine(fromRate, Channels, fromRate, frequency, Amplitude);
        return ArraySampleProvider.ReadAll(new ResamplingSampleProvider(source, toRate), ReadChunk);
    }

    private static double AmplitudeErrorDecibels(float[] output)
    {
        var measured = output.AsSpan(EdgeFrames * Channels, output.Length - (2 * EdgeFrames * Channels));
        var sum = 0.0;
        foreach (var sample in measured)
        {
            sum += sample * (double)sample;
        }

        var rms = Math.Sqrt(sum / measured.Length);
        var expectedRms = Amplitude / Math.Sqrt(2);
        return 20 * Math.Log10(rms / expectedRms);
    }
}
