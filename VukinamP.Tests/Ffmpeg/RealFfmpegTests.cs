using NAudio.Wave;
using VukinamP.Audio.Decoding;
using VukinamP.Ffmpeg;
using VukinamP.Tests.Audio;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Ffmpeg;

/// <summary>
/// Pravi FFmpeg, kad je već preuzet u folder alata programa (<c>%LOCALAPPDATA%\VukinamP\tools\ffmpeg</c>, posle prvog
/// fajla koji Windows ne ume) ili kad promenljiva okruženja <c>VUKINAMP_FFMPEG_DIR</c> pokazuje na folder sa
/// <c>ffmpeg.exe</c> i <c>ffprobe.exe</c>. Bez FFmpeg-a test se odmah završava (ništa se ne preuzima).
/// </summary>
public sealed class RealFfmpegTests : IDisposable
{
    private const string DirectoryVariable = "VUKINAMP_FFMPEG_DIR";
    private const float SampleTolerance = 2f / short.MaxValue;

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void FfmpegReader_DecodesSameSamplesAsMediaFoundation_AndSeeks()
    {
        if (FindTools() is not { } tools)
        {
            return;
        }

        var path = _directory.Combine("signal.wav");
        AudioTestFiles.WriteWav(path);
        var expected = ReadAll(AudioFileOpener.Open(path));

        using var reader = FfmpegAudioReader.Open(path, new FfmpegMedia(new FixedLocator(tools)));
        Assert.Equal(AudioTestFiles.SampleRate, reader.WaveFormat.SampleRate);
        Assert.Equal(AudioTestFiles.Channels, reader.WaveFormat.Channels);
        Assert.Equal(AudioTestFiles.Duration.TotalSeconds, reader.TotalTime.TotalSeconds, 2);

        var actual = ReadAll(reader, dispose: false);
        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.InRange(actual[i] - expected[i], -SampleTolerance, SampleTolerance);
        }

        // Premotavanje na pola: FFmpeg kreće ponovo tačno od te pozicije.
        reader.CurrentTime = TimeSpan.FromSeconds(0.5);
        var half = ReadAll(reader, dispose: false);
        Assert.InRange(half.Length, (expected.Length / 2) - (AudioTestFiles.Channels * 2), (expected.Length / 2) + (AudioTestFiles.Channels * 2));
        Assert.InRange(half[0] - expected[expected.Length - half.Length], -SampleTolerance, SampleTolerance);
    }

    private static FfmpegTools? FindTools()
    {
        var directory = Environment.GetEnvironmentVariable(DirectoryVariable)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VukinamP", "tools", "ffmpeg");
        var tools = new FfmpegTools(Path.Combine(directory, "ffmpeg.exe"), Path.Combine(directory, "ffprobe.exe"));
        return File.Exists(tools.FfmpegPath) && File.Exists(tools.FfprobePath) ? tools : null;
    }

    private static float[] ReadAll(WaveStream stream, bool dispose = true)
    {
        try
        {
            var provider = stream.ToSampleProvider();
            var samples = new List<float>();
            var buffer = new float[4096];
            int read;
            while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
            {
                samples.AddRange(buffer.AsSpan(0, read));
            }

            return [.. samples];
        }
        finally
        {
            if (dispose)
            {
                stream.Dispose();
            }
        }
    }

    private sealed class FixedLocator(FfmpegTools tools) : IFfmpegLocator
    {
        public Task<FfmpegTools> GetToolsAsync(CancellationToken cancellationToken = default) => Task.FromResult(tools);
    }
}
