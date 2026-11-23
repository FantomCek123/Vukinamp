using NAudio.Wave;
using VukinamP.Audio.Decoding;
using VukinamP.Audio.Loudness;
using VukinamP.Core.Media;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Audio;

/// <summary>Merenje glasnoće pravih fajlova (WAV preko Media Foundation-a), kao što se pesme puštaju.</summary>
public sealed class LoudnessAnalyzerTests : IDisposable
{
    private const double Tolerance = 0.1;
    private const double Level = -23;
    private const double Frequency = 1_000;
    private const int Seconds = 5;

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData(48_000)]
    [InlineData(44_100)]
    public void Analyze_StereoWav_MeasuresLoudnessAndPeak(int sampleRate)
    {
        var path = _directory.Combine("stereo.wav");
        WriteSine(path, sampleRate, channels: 2);

        var loudness = LoudnessAnalyzer.Instance.Analyze(path, CancellationToken.None);

        Assert.Equal(Level, loudness.IntegratedLoudness!.Value, Tolerance);
        Assert.Equal(Math.Pow(10, Level / 20), loudness.SamplePeak, 1e-3);
    }

    [Fact]
    public void Analyze_MonoWav_IsMeasuredAsPlayed_InBothChannels()
    {
        var path = _directory.Combine("mono.wav");
        WriteSine(path, 48_000, channels: 1);

        var loudness = LoudnessAnalyzer.Instance.Analyze(path, CancellationToken.None);

        // Mono se pušta u oba kanala, pa je glasan kao isti signal u stereu (ne 3 dB tiše, kao po BS.1770 za mono).
        Assert.Equal(Level, loudness.IntegratedLoudness!.Value, Tolerance);
    }

    [Fact]
    public void Analyze_SilentWav_IsNotMeasurable()
    {
        var path = _directory.Combine("silence.wav");
        using (var writer = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(48_000, 2)))
        {
            writer.WriteSamples(new float[48_000 * 2], 0, 48_000 * 2);
        }

        var loudness = LoudnessAnalyzer.Instance.Analyze(path, CancellationToken.None);

        Assert.Null(loudness.IntegratedLoudness);
        Assert.Equal(0, loudness.SamplePeak);
    }

    [Fact]
    public void Analyze_MissingFile_ThrowsNotFound()
    {
        var exception = Assert.Throws<AudioFileOpenException>(
            () => LoudnessAnalyzer.Instance.Analyze(_directory.Combine("missing.wav"), CancellationToken.None));

        Assert.Equal(MediaOpenError.NotFound, exception.Error);
    }

    [Fact]
    public void Analyze_Cancelled_Throws()
    {
        var path = _directory.Combine("stereo.wav");
        WriteSine(path, 48_000, channels: 2);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => LoudnessAnalyzer.Instance.Analyze(path, cancellation.Token));
    }

    [Fact]
    public void Analyze_Stream_SixChannels_IsMixedToStereoFirst()
    {
        // 5.1 sa signalom samo u levom i desnom prednjem kanalu: miks u stereo ga skalira, kao u deck-u.
        using var source = new TestWaveStream(48_000, 6, 48_000L * Seconds, (frame, channel) =>
            channel < 2 ? (float)(Math.Pow(10, Level / 20) * Math.Sin(2 * Math.PI * Frequency * frame / 48_000)) : 0f);

        var loudness = LoudnessAnalyzer.Analyze(source, CancellationToken.None);

        Assert.NotNull(loudness.IntegratedLoudness);
        Assert.True(loudness.IntegratedLoudness < Level, "Miks u stereo ne sme da pojača prednje kanale.");
        Assert.True(loudness.SamplePeak <= Math.Pow(10, Level / 20) + 1e-6);
    }

    private static void WriteSine(string path, int sampleRate, int channels)
    {
        var amplitude = Math.Pow(10, Level / 20);
        var frames = sampleRate * Seconds;
        var samples = new float[frames * channels];
        for (var frame = 0; frame < frames; frame++)
        {
            var value = (float)(amplitude * Math.Sin(2 * Math.PI * Frequency * frame / sampleRate));
            for (var channel = 0; channel < channels; channel++)
            {
                samples[(frame * channels) + channel] = value;
            }
        }

        using var writer = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels));
        writer.WriteSamples(samples, 0, samples.Length);
    }
}
