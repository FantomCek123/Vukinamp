using NAudio.Wave;
using VukinamP.Audio.Decoding;
using VukinamP.Core.Media;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Audio;

/// <summary>Dekodovanje pravih fajlova preko Media Foundation-a (radi na Windows-u sa Media Foundation-om).</summary>
public sealed class AudioFileOpenerTests : IDisposable
{
    // Gubitni formati dodaju tišinu na početku i kraju (enkoderski delay), pa trajanje nije tačno.
    private static readonly TimeSpan LossyDurationTolerance = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan LosslessDurationTolerance = TimeSpan.FromMilliseconds(1);

    // 16-bitni uzorak pretvoren u float je tačan do pola koraka kvantizacije.
    private const float LosslessSampleTolerance = 1f / short.MaxValue;

    // Sinus amplitude 0,5 ima RMS ≈ 0,354; gubitni dekoder mora da da približno to.
    private const double MinimumLossyRms = 0.25;
    private const double MaximumLossyRms = 0.45;

    private const int GarbageLength = 4096;

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData("signal.wav")]
    [InlineData("signal.flac")]
    public void Open_LosslessFile_DecodesExactSamples(string fileName)
    {
        var path = _directory.Combine(fileName);
        WriteFile(path);

        using var reader = AudioFileOpener.Open(path);

        AssertFloatStereo(reader.WaveFormat);
        Assert.Equal(AudioTestFiles.Duration.TotalMilliseconds, reader.TotalTime.TotalMilliseconds, LosslessDurationTolerance.TotalMilliseconds);

        var expected = AudioTestFiles.CreateSignal();
        var actual = ReadAllSamples(reader);

        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal((float)expected[i] / (short.MaxValue + 1), actual[i], LosslessSampleTolerance);
        }
    }

    [Theory]
    [InlineData("signal.mp3")]
    [InlineData("signal.m4a")]
    [InlineData("signal.mp4")]
    [InlineData("signal.wma")]
    public void Open_LossyFile_DecodesSignal(string fileName)
    {
        var path = _directory.Combine(fileName);
        WriteFile(path);

        using var reader = AudioFileOpener.Open(path);

        AssertFloatStereo(reader.WaveFormat);
        Assert.Equal(AudioTestFiles.Duration.TotalMilliseconds, reader.TotalTime.TotalMilliseconds, LossyDurationTolerance.TotalMilliseconds);

        var samples = ReadAllSamples(reader);
        var rms = Math.Sqrt(samples.Average(sample => (double)sample * sample));

        Assert.InRange(rms, MinimumLossyRms, MaximumLossyRms);
    }

    // AVI sa PCM zvukom (stari video fajlovi): zvuk je tačan; Windows AVI izvor preskoči prve dve milisekunde.
    [Fact]
    public void Open_Avi_DecodesPcmSound()
    {
        var path = _directory.Combine("stari spot.avi");
        Video.AviTestWriter.Write(path);

        using var reader = AudioFileOpener.Open(path);

        AssertFloatStereo(reader.WaveFormat);
        Assert.Equal(AudioTestFiles.Duration.TotalMilliseconds, reader.TotalTime.TotalMilliseconds, LossyDurationTolerance.TotalMilliseconds);

        var expected = AudioTestFiles.CreateSignal();
        var actual = ReadAllSamples(reader);
        Assert.InRange(actual.Length, expected.Length * 99 / 100, expected.Length);
        var skipped = expected.Length - actual.Length;
        for (var i = 0; i < actual.Length; i++)
        {
            Assert.Equal((float)expected[i + skipped] / (short.MaxValue + 1), actual[i], LosslessSampleTolerance);
        }
    }

    [Fact]
    public void Open_PathWithSerbianLettersAndHash_Opens()
    {
        var folder = _directory.Combine("Muzika ćčšđž");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "Đorđe #1 & 50%.wav");
        AudioTestFiles.WriteWav(path);

        using var reader = AudioFileOpener.Open(path);

        Assert.Equal(AudioTestFiles.Duration.TotalMilliseconds, reader.TotalTime.TotalMilliseconds, LosslessDurationTolerance.TotalMilliseconds);
        Assert.Equal(AudioTestFiles.CreateSignal().Length, ReadAllSamples(reader).Length);
    }

    [Fact]
    public async Task Open_ReadFromAnotherThread_Works()
    {
        var path = _directory.Combine("signal.wav");
        AudioTestFiles.WriteWav(path);
        using var reader = AudioFileOpener.Open(path);

        var length = await Task.Run(() => ReadAllSamples(reader).Length);

        Assert.Equal(AudioTestFiles.CreateSignal().Length, length);
    }

    [Fact]
    public void Open_AfterRewind_ReadsFromStartAgain()
    {
        var path = _directory.Combine("signal.wav");
        AudioTestFiles.WriteWav(path);
        using var reader = AudioFileOpener.Open(path);
        var first = ReadAllSamples(reader);

        reader.Position = 0;
        var second = ReadAllSamples(reader);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Open_MissingFile_ThrowsFileNotFound()
    {
        var path = _directory.Combine("nema.mp3");

        var exception = Assert.Throws<AudioFileOpenException>(() => AudioFileOpener.Open(path));

        Assert.Equal(MediaOpenError.NotFound, exception.Error);
        Assert.Equal(path, exception.FilePath);
    }

    [Fact]
    public void Open_MissingFolder_ThrowsFileNotFound()
    {
        var path = _directory.Combine("nema-foldera", "pesma.mp3");

        var exception = Assert.Throws<AudioFileOpenException>(() => AudioFileOpener.Open(path));

        Assert.Equal(MediaOpenError.NotFound, exception.Error);
    }

    [Theory]
    [InlineData("smece.mp3", GarbageLength)]
    [InlineData("smece.wav", GarbageLength)]
    [InlineData("smece.flac", GarbageLength)]
    [InlineData("smece.m4a", GarbageLength)]
    [InlineData("smece.txt", GarbageLength)]
    [InlineData("prazno.mp3", 0)]
    public void Open_NotAudio_ThrowsUnsupportedFormat(string fileName, int length)
    {
        var path = _directory.Combine(fileName);
        AudioTestFiles.WriteGarbage(path, length);

        var exception = Assert.Throws<AudioFileOpenException>(() => AudioFileOpener.Open(path));

        Assert.True(
            exception.Error == MediaOpenError.UnsupportedFormat,
            $"Očekivan UnsupportedFormat, a dobijen {exception.Error} (HRESULT 0x{exception.InnerException?.HResult:X8}).");
    }

    [Fact]
    public void Open_LockedFile_ThrowsUnreadable()
    {
        var path = _directory.Combine("zakljucan.wav");
        AudioTestFiles.WriteWav(path);
        using var lockStream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var exception = Assert.Throws<AudioFileOpenException>(() => AudioFileOpener.Open(path));

        Assert.True(
            exception.Error == MediaOpenError.Unreadable,
            $"Očekivan Unreadable, a dobijen {exception.Error} (HRESULT 0x{exception.InnerException?.HResult:X8}).");
    }

    private static void AssertFloatStereo(WaveFormat format)
    {
        Assert.Equal(WaveFormatEncoding.IeeeFloat, format.Encoding);
        Assert.Equal(AudioTestFiles.Channels, format.Channels);
        Assert.Equal(AudioTestFiles.SampleRate, format.SampleRate);
    }

    private static float[] ReadAllSamples(WaveStream reader)
    {
        var provider = reader.ToSampleProvider();
        var samples = new List<float>();
        var buffer = new float[provider.WaveFormat.SampleRate * provider.WaveFormat.Channels];

        int read;
        while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
        {
            samples.AddRange(buffer.AsSpan(0, read));
        }

        return [.. samples];
    }

    private void WriteFile(string path)
    {
        switch (Path.GetExtension(path))
        {
            case ".wav":
                AudioTestFiles.WriteWav(path);
                break;
            case ".flac":
                AudioTestFiles.WriteFlac(path);
                break;
            case ".mp3":
                AudioTestFiles.WriteMp3(path, _directory.Path);
                break;
            case ".avi":
                Video.AviTestWriter.Write(path);
                break;
            case ".wma":
                AudioTestFiles.WriteWma(path, _directory.Path);
                break;
            default:
                AudioTestFiles.WriteAac(path, _directory.Path);
                break;
        }
    }
}
