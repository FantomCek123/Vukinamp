using System.Runtime.InteropServices;
using NAudio.Wave;
using VuknamP.Audio.Decoding;
using VuknamP.Audio.Output;
using VuknamP.Audio.Simple;
using VuknamP.Tests.Infrastructure;

namespace VuknamP.Tests.Audio;

public sealed class SingleFilePlayerTests : IDisposable
{
    // AUDCLNT_E_DEVICE_INVALIDATED (uređaj izvučen) i HRESULT_FROM_WIN32(ERROR_NOT_FOUND) (nema uređaja).
    private const int AudioDeviceInvalidated = unchecked((int)0x88890004);
    private const int ElementNotFound = unchecked((int)0x80070490);

    private static readonly TimeSpan DurationTolerance = TimeSpan.FromMilliseconds(1);

    private readonly TempDirectory _directory = new();
    private readonly List<FakeWavePlayer> _outputs = [];
    private readonly SingleFilePlayer _player;
    private readonly string _firstFile;
    private readonly string _secondFile;

    public SingleFilePlayerTests()
    {
        _player = new SingleFilePlayer(CreateOutput);
        _firstFile = _directory.Combine("prva.wav");
        _secondFile = _directory.Combine("druga.flac");
        AudioTestFiles.WriteWav(_firstFile);
        AudioTestFiles.WriteFlac(_secondFile);
    }

    private FakeWavePlayer Output => _outputs[^1];

    private Exception? NextInitException { get; set; }

    public void Dispose()
    {
        _player.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public void New_IsEmpty()
    {
        Assert.Equal(SingleFilePlayerState.Empty, _player.State);
        Assert.Null(_player.FilePath);
        Assert.Equal(TimeSpan.Zero, _player.Position);
        Assert.Equal(TimeSpan.Zero, _player.Duration);
    }

    [Fact]
    public void Commands_WithoutFile_DoNothing()
    {
        _player.Play();
        _player.Pause();
        _player.Stop();

        Assert.Equal(SingleFilePlayerState.Empty, _player.State);
        Assert.Empty(_outputs);
    }

    [Fact]
    public async Task OpenAsync_OpensStoppedAtStart()
    {
        var changes = CountStateChanges();

        await _player.OpenAsync(_firstFile);

        Assert.Equal(SingleFilePlayerState.Stopped, _player.State);
        Assert.Equal(_firstFile, _player.FilePath);
        Assert.Equal(TimeSpan.Zero, _player.Position);
        Assert.Equal(AudioTestFiles.Duration.TotalMilliseconds, _player.Duration.TotalMilliseconds, DurationTolerance.TotalMilliseconds);
        Assert.NotNull(Output.Source);
        Assert.Equal(0, Output.PlayCount);
        Assert.Equal(1, changes.Count);
    }

    [Fact]
    public async Task Play_StartsOutput()
    {
        await _player.OpenAsync(_firstFile);

        _player.Play();

        Assert.Equal(SingleFilePlayerState.Playing, _player.State);
        Assert.Equal(1, Output.PlayCount);
    }

    [Fact]
    public async Task Play_WhenPlaying_DoesNothing()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();
        var changes = CountStateChanges();

        _player.Play();

        Assert.Equal(1, Output.PlayCount);
        Assert.Equal(0, changes.Count);
    }

    [Fact]
    public async Task PauseThenPlay_ResumesFromSamePosition()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();
        Output.ReadBytes(Output.OutputWaveFormat.AverageBytesPerSecond / 10);
        var position = _player.Position;

        _player.Pause();

        Assert.Equal(SingleFilePlayerState.Paused, _player.State);
        Assert.True(position > TimeSpan.Zero);
        Assert.Equal(position, _player.Position);

        _player.Play();

        Assert.Equal(SingleFilePlayerState.Playing, _player.State);
        Assert.Equal(position, _player.Position);
    }

    [Fact]
    public async Task Pause_WhenStopped_DoesNothing()
    {
        await _player.OpenAsync(_firstFile);

        _player.Pause();

        Assert.Equal(SingleFilePlayerState.Stopped, _player.State);
    }

    [Fact]
    public async Task Stop_RewindsWithoutEndedEvent()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();
        Output.ReadBytes(Output.OutputWaveFormat.AverageBytesPerSecond / 10);
        var ended = CountEnded();

        _player.Stop();

        Assert.Equal(SingleFilePlayerState.Stopped, _player.State);
        Assert.Equal(TimeSpan.Zero, _player.Position);
        Assert.Equal(PlaybackState.Stopped, Output.PlaybackState);
        Assert.Empty(ended);
    }

    [Fact]
    public async Task Stop_WhenPaused_Rewinds()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();
        Output.ReadBytes(Output.OutputWaveFormat.AverageBytesPerSecond / 10);
        _player.Pause();

        _player.Stop();

        Assert.Equal(SingleFilePlayerState.Stopped, _player.State);
        Assert.Equal(TimeSpan.Zero, _player.Position);
    }

    [Fact]
    public async Task EndOfFile_StopsRewindsAndRaisesEnded()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();
        var ended = CountEnded();
        var changes = CountStateChanges();

        Output.FinishPlayback();

        Assert.Equal(SingleFilePlayerState.Stopped, _player.State);
        Assert.Equal(TimeSpan.Zero, _player.Position);
        Assert.Single(ended);
        Assert.Null(ended[0].Error);
        Assert.Equal(1, changes.Count);
    }

    [Fact]
    public async Task EndOfFile_ThenPlay_StartsFromBeginning()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();
        Output.FinishPlayback();

        _player.Play();

        Assert.Equal(SingleFilePlayerState.Playing, _player.State);
        Assert.True(Output.ReadBytes(int.MaxValue) > 0);
    }

    [Fact]
    public async Task OutputError_RaisesEndedWithError()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();
        var ended = CountEnded();
        var error = Marshal.GetExceptionForHR(AudioDeviceInvalidated)!;

        Output.FinishPlayback(error);

        Assert.Equal(SingleFilePlayerState.Stopped, _player.State);
        Assert.Same(error, Assert.Single(ended).Error);
    }

    [Fact]
    public async Task OpenAsync_SecondFile_ClosesFirstAndIgnoresItsEvents()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();
        var first = Output;

        await _player.OpenAsync(_secondFile);
        var ended = CountEnded();
        first.FinishPlayback();

        Assert.True(first.IsDisposed);
        Assert.NotSame(first, Output);
        Assert.Equal(_secondFile, _player.FilePath);
        Assert.Equal(SingleFilePlayerState.Stopped, _player.State);
        Assert.Empty(ended);
    }

    [Fact]
    public async Task OpenAsync_MissingFile_KeepsCurrentFile()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();

        var exception = await Assert.ThrowsAsync<AudioFileOpenException>(
            () => _player.OpenAsync(_directory.Combine("nema.mp3")));

        Assert.Equal(AudioOpenError.FileNotFound, exception.Error);
        Assert.Equal(_firstFile, _player.FilePath);
        Assert.Equal(SingleFilePlayerState.Playing, _player.State);
        Assert.False(Output.IsDisposed);
    }

    [Fact]
    public async Task OpenAsync_OutputFails_ThrowsAudioOutputExceptionAndStaysEmpty()
    {
        var error = Marshal.GetExceptionForHR(ElementNotFound)!;
        NextInitException = error;

        var exception = await Assert.ThrowsAsync<AudioOutputException>(() => _player.OpenAsync(_firstFile));

        Assert.Same(error, exception.InnerException);
        Assert.True(Output.IsDisposed);
        Assert.Equal(SingleFilePlayerState.Empty, _player.State);
    }

    [Fact]
    public async Task Dispose_ClosesOutputAndRejectsCommands()
    {
        await _player.OpenAsync(_firstFile);
        _player.Play();
        var ended = CountEnded();

        _player.Dispose();

        Assert.True(Output.IsDisposed);
        Assert.Empty(ended);
        Assert.Throws<ObjectDisposedException>(_player.Play);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => _player.OpenAsync(_firstFile));
    }

    private FakeWavePlayer CreateOutput()
    {
        var output = new FakeWavePlayer { InitException = NextInitException };
        NextInitException = null;
        _outputs.Add(output);
        return output;
    }

    private Counter CountStateChanges()
    {
        var counter = new Counter();
        _player.StateChanged += (_, _) => counter.Count++;
        return counter;
    }

    private List<PlaybackEndedEventArgs> CountEnded()
    {
        var ended = new List<PlaybackEndedEventArgs>();
        _player.PlaybackEnded += (_, e) => ended.Add(e);
        return ended;
    }

    private sealed class Counter
    {
        public int Count { get; set; }
    }
}
