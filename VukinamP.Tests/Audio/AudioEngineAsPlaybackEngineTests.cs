using Microsoft.Extensions.Time.Testing;
using VukinamP.Audio.Decoding;
using VukinamP.Audio.Engine;
using VukinamP.Core.Engine;
using VukinamP.Core.Media;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Audio;

/// <summary>Engine kako ga vidi kontroler: kroz <see cref="IPlaybackEngine"/>, sa pravim fajlovima.</summary>
public sealed class AudioEngineAsPlaybackEngineTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly TempDirectory _directory = new();
    private readonly FakeAudioOutputFactory _factory = new();
    private readonly AudioEngine _audioEngine;

    public AudioEngineAsPlaybackEngineTests()
    {
        _audioEngine = new AudioEngine(_factory, new FakeTimeProvider());
    }

    private IPlaybackEngine Engine => _audioEngine;

    public void Dispose()
    {
        _audioEngine.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task PrepareAsync_LocalFile_PreparesTrackThatCanBePlayed()
    {
        var path = _directory.Combine("signal.wav");
        AudioTestFiles.WriteWav(path);

        var track = await Engine.PrepareAsync(new PlayableMedia(path), TimeSpan.Zero).WaitAsync(Timeout);
        Engine.Play(track);

        Assert.IsType<EngineTrack>(track);
        Assert.Same(track, _audioEngine.CurrentTrack);
        Assert.Equal(AudioTestFiles.Duration.TotalMilliseconds, track.Duration.TotalMilliseconds, 1);
        Assert.Null(track.Error);
        Assert.True(track.DecodedDuration > TimeSpan.Zero);
    }

    [Fact]
    public async Task PrepareAsync_MissingFile_ThrowsMediaOpenException()
    {
        var path = _directory.Combine("nestao.mp3");

        var exception = await Assert.ThrowsAnyAsync<MediaOpenException>(() => Engine.PrepareAsync(new PlayableMedia(path), TimeSpan.Zero));

        Assert.IsType<AudioFileOpenException>(exception);
        Assert.Equal(MediaOpenError.NotFound, exception.Error);
    }

    [Fact]
    public void Play_TrackFromOtherEngine_Throws() =>
        Assert.Throws<ArgumentException>(() => Engine.Play(new FakeTrack()));

    [Fact]
    public void VolumeAndBalance_AreSharedWithEngine()
    {
        Engine.Volume = 0.5f;
        Engine.Balance = -0.5f;

        Assert.Equal(0.5f, _audioEngine.Volume);
        Assert.Equal(-0.5f, _audioEngine.Balance);
    }

    private sealed class FakeTrack : IEngineTrack
    {
        public TimeSpan Position => TimeSpan.Zero;

        public TimeSpan Duration => TimeSpan.Zero;

        public bool IsSeeking => false;

        public Exception? Error => null;

        public TimeSpan DecodedDuration => TimeSpan.Zero;

        public bool IsDone => false;

        public void Dispose()
        {
        }
    }
}
