using VukinamP.Audio.Decoding;
using VukinamP.Core.Media;
using VukinamP.Ffmpeg;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Otvaranje lokalnog fajla: Media Foundation prvi, FFmpeg samo kad Windows ne zna format; bez FFmpeg-a pesma se odbija
/// kao i ranije (preskače se).
/// </summary>
public sealed class LocalAudioFileOpenerTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void WindowsFormat_OpensWithMediaFoundation_WithoutTouchingFfmpeg()
    {
        var path = _directory.Combine("pesma.wav");
        AudioTestFiles.WriteWav(path);
        var locator = new CountingLocator();
        var opener = new LocalAudioFileOpener(new FfmpegMedia(locator));

        using var reader = opener.Open(path);

        Assert.IsNotType<FfmpegAudioReader>(reader);
        Assert.Equal(0, locator.Calls);
    }

    [Fact]
    public void UnknownFormat_AsksForFfmpeg_AndWhenUnavailable_IsUnsupported()
    {
        var path = _directory.Combine("epizoda.mkv");
        File.WriteAllBytes(path, [.. Enumerable.Range(0, 4096).Select(i => (byte)(i * 31))]);
        var locator = new CountingLocator();
        var opener = new LocalAudioFileOpener(new FfmpegMedia(locator));

        var exception = Assert.Throws<AudioFileOpenException>(() => opener.Open(path));

        Assert.Equal(MediaOpenError.UnsupportedFormat, exception.Error);
        Assert.Equal(1, locator.Calls);
    }

    [Fact]
    public void WithoutFfmpeg_UnknownFormat_IsUnsupported()
    {
        var path = _directory.Combine("pesma.opus");
        File.WriteAllBytes(path, new byte[4096]);

        var exception = Assert.Throws<AudioFileOpenException>(() => LocalAudioFileOpener.MediaFoundationOnly.Open(path));

        Assert.Equal(MediaOpenError.UnsupportedFormat, exception.Error);
    }

    [Fact]
    public void MissingFile_IsNotFound_AndDoesNotAskForFfmpeg()
    {
        var locator = new CountingLocator();
        var opener = new LocalAudioFileOpener(new FfmpegMedia(locator));

        var exception = Assert.Throws<AudioFileOpenException>(() => opener.Open(_directory.Combine("nema.mkv")));

        Assert.Equal(MediaOpenError.NotFound, exception.Error);
        Assert.Equal(0, locator.Calls);
    }

    private sealed class CountingLocator : IFfmpegLocator
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public Task<FfmpegTools> GetToolsAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            return Task.FromException<FfmpegTools>(new FfmpegUnavailableException("Nema interneta (test)."));
        }
    }
}
