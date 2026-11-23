using VukinamP.Audio.Loudness;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Merač glasnoće na sintetičkim signalima: test slučajevi 1–5 iz EBU Tech 3341 (stereo sinus 1 kHz, tolerancija
/// ±0,1 LU), koeficijenti K-filtera iz ITU-R BS.1770 i frekvencijska karakteristika K-filtera.
/// </summary>
public sealed class LoudnessMeterTests
{
    private const int Rate = 48_000;
    private const double Tolerance = 0.1;
    private const double ReferenceFrequency = 1_000;

    // Signal se pravi i meri u komadima, da ni dug test ne drži ceo signal u memoriji.
    private const int ChunkFrames = 4_800;

    [Fact]
    public void KWeightingFilter_At48kHz_MatchesCoefficientsFromStandard()
    {
        var filter = new KWeightingFilter(Rate, channels: 2);

        Assert.Equal(1.53512485958697, filter.Shelf.B0, 1e-10);
        Assert.Equal(-2.69169618940638, filter.Shelf.B1, 1e-10);
        Assert.Equal(1.19839281085285, filter.Shelf.B2, 1e-10);
        Assert.Equal(-1.69065929318241, filter.Shelf.A1, 1e-10);
        Assert.Equal(0.73248077421585, filter.Shelf.A2, 1e-10);

        Assert.Equal(1.0, filter.HighPass.B0);
        Assert.Equal(-2.0, filter.HighPass.B1);
        Assert.Equal(1.0, filter.HighPass.B2);
        Assert.Equal(-1.99004745483398, filter.HighPass.A1, 1e-10);
        Assert.Equal(0.99007225036621, filter.HighPass.A2, 1e-10);
    }

    [Fact]
    public void KWeightingFilter_TooLowSampleRate_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new KWeightingFilter(KWeightingFilter.MinSampleRate - 1, channels: 2));

    [Theory]
    [InlineData(-23.0)]
    [InlineData(-33.0)]
    public void Ebu3341_Cases1And2_StereoSine(double level)
    {
        var meter = new LoudnessMeter(Rate, 2);
        var signal = new SineSignal(meter, ReferenceFrequency);

        signal.Add(level, seconds: 20);

        Assert.Equal(level, meter.IntegratedLoudness!.Value, Tolerance);
    }

    [Fact]
    public void Ebu3341_Case3_QuietPartsBelowRelativeGateAreIgnored()
    {
        var meter = new LoudnessMeter(Rate, 2);
        var signal = new SineSignal(meter, ReferenceFrequency);

        signal.Add(-36, seconds: 10);
        signal.Add(-23, seconds: 60);
        signal.Add(-36, seconds: 10);

        Assert.Equal(-23.0, meter.IntegratedLoudness!.Value, Tolerance);
    }

    [Fact]
    public void Ebu3341_Case4_PartsBelowAbsoluteAndRelativeGateAreIgnored()
    {
        var meter = new LoudnessMeter(Rate, 2);
        var signal = new SineSignal(meter, ReferenceFrequency);

        signal.Add(-72, seconds: 10);
        signal.Add(-36, seconds: 10);
        signal.Add(-23, seconds: 60);
        signal.Add(-36, seconds: 10);
        signal.Add(-72, seconds: 10);

        Assert.Equal(-23.0, meter.IntegratedLoudness!.Value, Tolerance);
    }

    [Fact]
    public void Ebu3341_Case5_PartsAboveRelativeGateAreAveraged()
    {
        var meter = new LoudnessMeter(Rate, 2);
        var signal = new SineSignal(meter, ReferenceFrequency);

        signal.Add(-26, seconds: 20);
        signal.Add(-20, seconds: 20.1);
        signal.Add(-26, seconds: 20);

        Assert.Equal(-23.0, meter.IntegratedLoudness!.Value, Tolerance);
    }

    [Theory]
    [InlineData(44_100)]
    [InlineData(96_000)]
    [InlineData(22_050)]
    public void OtherSampleRates_GiveSameLoudness(int sampleRate)
    {
        var meter = new LoudnessMeter(sampleRate, 2);
        var signal = new SineSignal(meter, ReferenceFrequency);

        signal.Add(-23, seconds: 10);

        Assert.Equal(-23.0, meter.IntegratedLoudness!.Value, Tolerance);
    }

    [Fact]
    public void SingleChannel_IsThreeDecibelsQuieterThanSameSignalInBothChannels()
    {
        var meter = new LoudnessMeter(Rate, 1);
        var signal = new SineSignal(meter, ReferenceFrequency);

        signal.Add(-23, seconds: 10);

        // Iz standarda: 0 dBFS sinus 1 kHz u jednom kanalu daje −3,01 LUFS.
        Assert.Equal(-26.01, meter.IntegratedLoudness!.Value, Tolerance);
    }

    [Theory]
    [InlineData(10_000, -19.649)]
    [InlineData(100, -24.825)]
    [InlineData(20, -36.966)]
    public void KWeighting_BoostsHighAndCutsLowFrequencies(double frequency, double expected)
    {
        // Očekivano: −23 dB + pojačanje K-filtera na toj frekvenciji − 0,691 (pomak iz standarda).
        var meter = new LoudnessMeter(Rate, 2);
        var signal = new SineSignal(meter, frequency);

        signal.Add(-23, seconds: 20);

        Assert.Equal(expected, meter.IntegratedLoudness!.Value, Tolerance);
    }

    [Fact]
    public void SamplePeak_IsLargestAbsoluteSample()
    {
        var meter = new LoudnessMeter(Rate, 2);
        float[] samples = [0.1f, -0.2f, 0.75f, -0.9f, 0.3f, 0f];

        meter.Process(samples);

        Assert.Equal(0.9, meter.SamplePeak, 1e-6);
        Assert.Equal(3, meter.FramesProcessed);
    }

    [Fact]
    public void Silence_IsNotMeasurable()
    {
        var meter = new LoudnessMeter(Rate, 2);

        meter.Process(new float[Rate * 2 * 2]);

        Assert.Null(meter.IntegratedLoudness);
        Assert.Equal(0, meter.SamplePeak);
        Assert.Equal(17, meter.BlockCount);
        Assert.False(meter.GetResult().IsMeasurable);
    }

    [Fact]
    public void ShorterThanOneBlock_IsNotMeasurable_FirstFullBlockIs()
    {
        var meter = new LoudnessMeter(Rate, 2);
        var signal = new SineSignal(meter, ReferenceFrequency);

        signal.Add(-23, seconds: 0.399);
        Assert.Null(meter.IntegratedLoudness);
        Assert.Equal(0, meter.BlockCount);
        Assert.True(meter.SamplePeak > 0);

        signal.Add(-23, seconds: 0.001);
        Assert.Equal(1, meter.BlockCount);
        Assert.NotNull(meter.IntegratedLoudness);
    }

    [Fact]
    public void ChunkSize_DoesNotChangeResult()
    {
        var whole = new LoudnessMeter(Rate, 2);
        var pieces = new LoudnessMeter(Rate, 2);
        var samples = new float[Rate * 3 * 2];
        for (var frame = 0; frame < samples.Length / 2; frame++)
        {
            samples[frame * 2] = (float)(0.3 * Math.Sin(2 * Math.PI * 440 * frame / Rate));
            samples[(frame * 2) + 1] = (float)(0.1 * Math.Sin(2 * Math.PI * 3_000 * frame / Rate));
        }

        whole.Process(samples);
        for (var offset = 0; offset < samples.Length; offset += 1_234)
        {
            pieces.Process(samples.AsSpan(offset, Math.Min(1_234, samples.Length - offset)));
        }

        Assert.Equal(whole.IntegratedLoudness!.Value, pieces.IntegratedLoudness!.Value, 1e-9);
        Assert.Equal(whole.SamplePeak, pieces.SamplePeak);
        Assert.Equal(whole.BlockCount, pieces.BlockCount);
    }

    [Fact]
    public void NonFiniteSamples_CountAsSilence()
    {
        var meter = new LoudnessMeter(Rate, 2);
        var signal = new SineSignal(meter, ReferenceFrequency);

        signal.Add(-23, seconds: 5);
        meter.Process([float.NaN, float.PositiveInfinity]);
        signal.Add(-23, seconds: 5);

        Assert.Equal(-23.0, meter.IntegratedLoudness!.Value, Tolerance);
        Assert.True(meter.SamplePeak < 1);
    }

    [Fact]
    public void PartialFrame_Throws()
    {
        var meter = new LoudnessMeter(Rate, 2);

        Assert.Throws<ArgumentException>(() => meter.Process(new float[3]));
    }

    /// <summary>Sinus iste frekvencije u svim kanalima, sa kontinuiranom fazom preko delova različite jačine.</summary>
    private sealed class SineSignal(LoudnessMeter meter, double frequency)
    {
        private readonly float[] _chunk = new float[ChunkFrames * meter.Channels];
        private long _frame;

        /// <param name="level">Vrh sinusa u dBFS.</param>
        public void Add(double level, double seconds)
        {
            var amplitude = Math.Pow(10, level / 20);
            var remaining = (long)Math.Round(seconds * meter.SampleRate);
            var channels = meter.Channels;

            while (remaining > 0)
            {
                var frames = (int)Math.Min(ChunkFrames, remaining);
                for (var i = 0; i < frames; i++)
                {
                    var value = (float)(amplitude * Math.Sin(2 * Math.PI * frequency * (_frame + i) / meter.SampleRate));
                    for (var channel = 0; channel < channels; channel++)
                    {
                        _chunk[(i * channels) + channel] = value;
                    }
                }

                meter.Process(_chunk.AsSpan(0, frames * channels));
                _frame += frames;
                remaining -= frames;
            }
        }
    }
}
