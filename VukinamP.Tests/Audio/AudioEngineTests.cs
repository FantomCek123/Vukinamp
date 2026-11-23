using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Audio.Decoding;
using VukinamP.Audio.Engine;
using VukinamP.Audio.Output;
using VukinamP.Core.Engine;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Engine sa lažnim izlazom: test čita lanac sam, kao audio nit, u blokovima od 10 ms, pa je sve deterministično.
/// Pesme su rampe (vrednost = okvir · <see cref="Scale"/>), pa se iz izlaza tačno vidi koja pozicija pesme svira.
/// </summary>
public sealed class AudioEngineTests : IDisposable
{
    private const int Rate = 48_000;
    private const double Scale = 1e-6;
    private const int BlockFrames = 480;
    private const long LongTrackFrames = Rate * 20L;

    // Kašnjenje limitera (5 ms − 1 okvir), ručni fade (300 ms) i fade pauze (150 ms) u okvirima.
    private const int LimiterLatency = 239;
    private const int ManualFadeFrames = Rate * 3 / 10;
    private const int PauseFadeFrames = Rate * 15 / 100;

    // Pre puštanja (tišina): nekoliko blokova posle fade-a.
    private const int SettleFrames = BlockFrames * 2;

    private const int CrossfadeWarmupBlocks = 5;
    private const int CrossfadeMeasuredBlocks = 20;

    // AUDCLNT_E_DEVICE_INVALIDATED: uređaj je izvučen.
    private const int AudioDeviceInvalidated = unchecked((int)0x88890004);

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PlayableBuffer = TimeSpan.FromSeconds(2);

    private readonly FakeTimeProvider _time = new();
    private readonly FakeAudioOutputFactory _factory = new();
    private readonly List<TestWaveStream> _sources = [];
    private readonly List<ManualResetEventSlim> _gates = [];
    private readonly AudioEngine _engine;
    private long _outputFrames;

    public AudioEngineTests()
    {
        _engine = new AudioEngine(_factory, _time);
    }

    public void Dispose()
    {
        foreach (var gate in _gates)
        {
            gate.Set();
        }

        _engine.Dispose();

        foreach (var gate in _gates)
        {
            gate.Dispose();
        }
    }

    [Fact]
    public void New_UsesDeviceSampleRateAndIsStopped()
    {
        var factory = new FakeAudioOutputFactory { SampleRate = 44_100 };
        using var engine = new AudioEngine(factory, _time);

        Assert.Equal(44_100, engine.SampleRate);
        Assert.Equal(AudioEngineState.Stopped, engine.State);
        Assert.Null(engine.CurrentTrack);
        Assert.Equal(AudioOutputState.Stopped, engine.OutputState);
        Assert.Equal(1f, engine.Volume);
        Assert.Equal(0f, engine.Balance);
    }

    // Slika videa prati zvuk koji se čuje: pročitan zvuk kasni za bafer izlaza i pogled unapred limitera.
    [Fact]
    public void OutputLatency_IsOutputBufferPlusLimiterLookahead()
    {
        var factory = new FakeAudioOutputFactory { OutputLatency = TimeSpan.FromMilliseconds(100) };
        using var engine = new AudioEngine(factory, _time);

        Assert.Equal(TimeSpan.FromMilliseconds(105), engine.OutputLatency);
        Assert.Equal(TimeSpan.FromMilliseconds(105), ((IPlaybackEngine)engine).OutputLatency);
        using var wasapi = new WasapiOutputFactory();
        Assert.Equal(TimeSpan.FromMilliseconds(WasapiOutputFactory.DefaultLatencyMilliseconds), wasapi.OutputLatency);
    }

    [Fact]
    public void New_WithOutputDevice_UsesItsSampleRateAndOpensOnIt()
    {
        const string Device = "{usb-dac}";
        var factory = new FakeAudioOutputFactory { SampleRate = 48_000 };
        factory.AvailableDevices.Add(Device);
        factory.DeviceSampleRates[Device] = 96_000;
        using var engine = new AudioEngine(factory, _time, new AudioEngineOptions { OutputDeviceId = Device });

        Assert.Equal(96_000, engine.SampleRate);
        Assert.Equal(Device, factory.CurrentDevice);
        Assert.Equal(Device, engine.OutputDeviceId);
        Assert.False(engine.IsUsingFallbackDevice);
    }

    [Fact]
    public void New_WithMissingOutputDevice_UsesDefaultDeviceAndRate()
    {
        var factory = new FakeAudioOutputFactory { SampleRate = 44_100 };
        using var engine = new AudioEngine(factory, _time, new AudioEngineOptions { OutputDeviceId = "{missing}" });

        Assert.Equal(44_100, engine.SampleRate);
        Assert.Null(factory.CurrentDevice);
        Assert.True(engine.IsUsingFallbackDevice);
    }

    [Fact]
    public void OutputDeviceId_Change_MovesOutputKeepingSampleRate()
    {
        const string Device = "{usb-dac}";
        _factory.AvailableDevices.Add(Device);
        _factory.DeviceSampleRates[Device] = 96_000;
        var rate = _engine.SampleRate;

        _engine.OutputDeviceId = Device;
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(Device, _factory.CurrentDevice);
        Assert.Equal(rate, _engine.SampleRate);
    }

    [Fact]
    public void Options_BlankOutputDevice_IsDefault()
    {
        Assert.Null(new AudioEngineOptions { OutputDeviceId = " " }.OutputDeviceId);
    }

    [Fact]
    public void New_WithoutDevice_UsesDefaultRateAndWaitsForDevice()
    {
        var factory = new FakeAudioOutputFactory { HasDevice = false };
        using var engine = new AudioEngine(factory, _time);

        Assert.Equal(48_000, engine.SampleRate);
        Assert.Equal(AudioOutputState.NoDevice, engine.OutputState);
    }

    [Fact]
    public async Task Play_OutputsTrackExactlyAfterLimiterDelay()
    {
        var track = await PrepareAndPlayAsync(RampOpener());

        Assert.Equal(AudioEngineState.Playing, _engine.State);
        Assert.Same(track, _engine.CurrentTrack);
        Assert.Equal(AudioOutputState.Playing, _engine.OutputState);

        var output = ReadOutput(Rate / 2);

        for (var frame = 0; frame < LimiterLatency; frame++)
        {
            Assert.Equal(0f, output[frame * 2]);
        }

        for (var frame = LimiterLatency; frame < Rate / 2; frame++)
        {
            Assert.Equal(Ramp(frame - LimiterLatency), output[frame * 2]);
            Assert.Equal(Ramp(frame - LimiterLatency), output[(frame * 2) + 1]);
        }

        Assert.Equal(TimeSpan.FromSeconds(0.5), track.Position);
        Assert.Equal(TimeSpan.FromSeconds(20), track.Duration);
        Assert.Equal(0, _engine.UnderrunCount);
    }

    [Fact]
    public async Task Play_FromMiddleOfTrack_FadesIn()
    {
        var track = await _engine.PrepareAsync(RampOpener(), TimeSpan.FromSeconds(1));
        WaitBuffered(track, PlayableBuffer);
        _engine.Play(track);

        var output = ReadOutput(ManualFadeFrames + LimiterLatency + SettleFrames);

        Assert.True(output[LimiterLatency * 2] < Ramp(Rate) * 0.01f);
        var last = (int)_outputFrames - 1;
        Assert.Equal(Ramp(Rate + last - LimiterLatency), output[last * 2]);
    }

    [Fact]
    public async Task Volume_ScalesOutputAfterOneBlock()
    {
        await PrepareAndPlayAsync(RampOpener());
        ReadOutput(Rate / 10);

        _engine.Volume = 0.5f;
        ReadOutput(BlockFrames * 2);
        var start = _outputFrames;
        var output = ReadOutput(BlockFrames);

        for (var i = 0; i < BlockFrames; i++)
        {
            Assert.Equal(Ramp(start + i - LimiterLatency) * 0.125f, output[i * 2]);
        }

        Assert.Equal(0.5f, _engine.Volume);
    }

    [Fact]
    public void Volume_OutOfRange_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _engine.Volume = 1.5f);

    [Fact]
    public async Task Balance_FullLeft_SilencesRight()
    {
        await PrepareAndPlayAsync(RampOpener());
        ReadOutput(Rate / 10);

        _engine.Balance = -1f;
        ReadOutput(BlockFrames * 2);
        var start = _outputFrames;
        var output = ReadOutput(BlockFrames);

        for (var i = 0; i < BlockFrames; i++)
        {
            Assert.Equal(Ramp(start + i - LimiterLatency), output[i * 2]);
            Assert.Equal(0f, output[(i * 2) + 1]);
        }
    }

    [Fact]
    public async Task Pause_FadesOutHoldsPositionPausesOutputAndResumes()
    {
        var track = await PrepareAndPlayAsync(RampOpener());
        ReadOutput(Rate / 10);

        _engine.Pause();
        Assert.Equal(AudioEngineState.Paused, _engine.State);

        var faded = ReadOutput(PauseFadeFrames + LimiterLatency + SettleFrames);
        Assert.Equal(TimeSpan.FromSeconds(0.25), track.Position);
        Assert.Equal(0f, faded[^1]);

        ReadOutput(Rate / 10);
        Assert.Equal(TimeSpan.FromSeconds(0.25), track.Position);

        _time.Advance(AudioEngine.MaintenanceInterval);
        Assert.Equal(AudioOutputState.Paused, _engine.OutputState);

        _engine.Resume();
        Assert.Equal(AudioEngineState.Playing, _engine.State);
        Assert.Equal(AudioOutputState.Playing, _engine.OutputState);

        WaitBuffered(track, PlayableBuffer);
        ReadOutput(Rate / 10);
        Assert.Equal(TimeSpan.FromSeconds(0.35), track.Position);
    }

    [Fact]
    public async Task Play_CurrentTrackWhilePaused_Resumes()
    {
        var track = await PrepareAndPlayAsync(RampOpener());
        _engine.Pause();

        _engine.Play(track);

        Assert.Equal(AudioEngineState.Playing, _engine.State);
        Assert.Same(track, _engine.CurrentTrack);
    }

    [Fact]
    public async Task Stop_FadesOutClosesTrackAndPausesOutput()
    {
        var track = await PrepareAndPlayAsync(RampOpener());
        ReadOutput(Rate / 10);

        _engine.Stop();

        Assert.Equal(AudioEngineState.Stopped, _engine.State);
        Assert.Null(_engine.CurrentTrack);
        Assert.False(track.IsDone);

        var output = ReadOutput(ManualFadeFrames + LimiterLatency + SettleFrames);
        _time.Advance(AudioEngine.MaintenanceInterval);

        Assert.Equal(0f, output[^1]);
        Assert.True(track.IsDone);
        Assert.True(_sources[0].IsDisposed);
        Assert.Equal(AudioOutputState.Paused, _engine.OutputState);
    }

    [Fact]
    public async Task Play_SecondTrack_FadesOutFirstAndClosesIt()
    {
        var first = await PrepareAndPlayAsync(RampOpener());
        ReadOutput(Rate / 10);
        var switchFrame = _outputFrames;

        var second = await _engine.PrepareAsync(RampOpener());
        WaitBuffered(second, PlayableBuffer);
        _engine.Play(second);

        Assert.Same(second, _engine.CurrentTrack);
        Assert.False(first.IsDone);

        var output = ReadOutput(ManualFadeFrames + LimiterLatency + SettleFrames);
        _time.Advance(AudioEngine.MaintenanceInterval);

        var last = (int)(_outputFrames - switchFrame) - 1;
        Assert.Equal(Ramp(last - LimiterLatency), output[last * 2]);
        Assert.True(first.IsDone);
        Assert.True(_sources[0].IsDisposed);
        Assert.False(second.IsDone);
        Assert.Equal(AudioEngineState.Playing, _engine.State);
    }

    [Fact]
    public async Task TrackEnded_IsRaisedAtNaturalEnd()
    {
        EngineTrackEndedEventArgs? ended = null;
        _engine.TrackEnded += (_, e) => ended = e;
        var track = await _engine.PrepareAsync(RampOpener(frames: Rate / 5));
        WaitBuffered(track, TimeSpan.FromSeconds(0.2));
        _engine.Play(track);

        ReadOutput(Rate / 2);
        _time.Advance(AudioEngine.MaintenanceInterval);

        Assert.NotNull(ended);
        Assert.Same(track, ended.Track);
        Assert.Null(ended.Error);
        Assert.Null(_engine.CurrentTrack);
        Assert.Equal(AudioEngineState.Stopped, _engine.State);
        Assert.True(track.IsDone);
        Assert.Equal(AudioOutputState.Paused, _engine.OutputState);
    }

    [Fact]
    public async Task TrackEnded_AfterDecoderError_ReportsError()
    {
        EngineTrackEndedEventArgs? ended = null;
        _engine.TrackEnded += (_, e) => ended = e;
        var track = await _engine.PrepareAsync(Register(() =>
            new TestWaveStream(Rate, 2, LongTrackFrames, (frame, _) => Ramp(frame)) { FailAfterFrames = Rate / 10 }));
        _engine.Play(track);

        ReadOutput(Rate / 2);
        _time.Advance(AudioEngine.MaintenanceInterval);

        Assert.NotNull(ended);
        Assert.IsType<IOException>(ended.Error);
    }

    [Fact]
    public async Task TrackEndedHandlerThrows_EngineKeepsWorking()
    {
        _engine.TrackEnded += (_, _) => throw new InvalidOperationException("Slušalac je pukao.");
        var track = await _engine.PrepareAsync(RampOpener(frames: Rate / 5));
        WaitBuffered(track, TimeSpan.FromSeconds(0.2));
        _engine.Play(track);
        ReadOutput(Rate / 2);

        _time.Advance(AudioEngine.MaintenanceInterval);

        Assert.True(track.IsDone);
        var next = await PrepareAndPlayAsync(RampOpener());
        Assert.Same(next, _engine.CurrentTrack);
    }

    [Fact]
    public async Task SeekAsync_ShowsTargetWhilePreparingThenPlaysFromTarget()
    {
        var gate = CreateGate();
        var track = await PrepareAndPlayAsync(RampOpener(gateForCall: call => call == 1 ? gate : null));
        ReadOutput(Rate / 10);
        var seekFrame = _outputFrames;

        var seek = _engine.SeekAsync(TimeSpan.FromSeconds(5));

        Assert.True(track.IsSeeking);
        Assert.Equal(TimeSpan.FromSeconds(5), track.Position);
        Assert.False(seek.IsCompleted);

        gate.Set();
        await seek.WaitAsync(Timeout);

        Assert.False(track.IsSeeking);
        Assert.Equal(TimeSpan.FromSeconds(5), track.Position);

        WaitBuffered(track, PlayableBuffer);
        var output = ReadOutput(ManualFadeFrames + LimiterLatency + SettleFrames);
        _time.Advance(AudioEngine.MaintenanceInterval);

        var last = (int)(_outputFrames - seekFrame) - 1;
        Assert.Equal(Ramp((Rate * 5) + last - LimiterLatency), output[last * 2]);
        Assert.True(_sources[0].IsDisposed);
        Assert.False(track.IsDone);
        Assert.Same(track, _engine.CurrentTrack);
    }

    [Fact]
    public async Task SeekAsync_WhilePaused_SwapsAtOnceAndResumesFromTarget()
    {
        var track = await PrepareAndPlayAsync(RampOpener());
        ReadOutput(Rate / 10);
        _engine.Pause();
        ReadOutput(PauseFadeFrames + SettleFrames);

        await _engine.SeekAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(TimeSpan.FromSeconds(2), track.Position);
        Assert.True(_sources[0].IsDisposed);

        _engine.Resume();
        WaitBuffered(track, PlayableBuffer);
        ReadOutput(Rate / 10);
        Assert.Equal(TimeSpan.FromSeconds(2.1), track.Position);
    }

    [Fact]
    public async Task SeekAsync_NewerSeekWins()
    {
        var gate = CreateGate();
        var track = await PrepareAndPlayAsync(RampOpener(gateForCall: call => call == 1 ? gate : null));
        ReadOutput(Rate / 10);

        var first = _engine.SeekAsync(TimeSpan.FromSeconds(5));

        // Prvi seek mora da otvori (zaključan) izvor pre drugog, da kapija pripadne baš njemu.
        WaitUntil(() => _sources.Count == 2);
        await _engine.SeekAsync(TimeSpan.FromSeconds(2)).WaitAsync(Timeout);
        Assert.Equal(TimeSpan.FromSeconds(2), track.Position);

        gate.Set();
        await first.WaitAsync(Timeout);

        Assert.Equal(TimeSpan.FromSeconds(2), track.Position);
        WaitUntil(() => _sources[1].IsDisposed);
    }

    [Fact]
    public async Task SeekAsync_OpenerFails_KeepsPlayingOldDeckAndThrows()
    {
        var calls = 0;
        var track = await PrepareAndPlayAsync(Register(() =>
            calls++ == 0 ? TestWaveStream.Ramp(Rate, LongTrackFrames, Scale) : throw new IOException("Fajl je nestao.")));
        ReadOutput(Rate / 10);

        await Assert.ThrowsAsync<IOException>(() => _engine.SeekAsync(TimeSpan.FromSeconds(5)));

        Assert.False(track.IsSeeking);
        Assert.Same(track, _engine.CurrentTrack);
        Assert.Equal(TimeSpan.FromSeconds(0.1), track.Position);
    }

    [Fact]
    public async Task SeekAsync_WithoutTrack_DoesNothing()
    {
        await _engine.SeekAsync(TimeSpan.FromSeconds(1));

        Assert.Null(_engine.CurrentTrack);
    }

    [Fact]
    public async Task Stop_CancelsPendingSeek()
    {
        var gate = CreateGate();
        var track = await PrepareAndPlayAsync(RampOpener(gateForCall: call => call == 1 ? gate : null));
        var seek = _engine.SeekAsync(TimeSpan.FromSeconds(5));

        _engine.Stop();
        gate.Set();
        await seek.WaitAsync(Timeout);

        Assert.Null(_engine.CurrentTrack);
        Assert.False(track.IsSeeking);
    }

    [Fact]
    public async Task PrepareAsync_OpenerThrows_Propagates()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".mp3");

        await Assert.ThrowsAsync<AudioFileOpenException>(() => _engine.PrepareAsync(() => AudioFileOpener.Open(missing)));
    }

    [Fact]
    public async Task Track_DisposedBeforePlay_ClosesSourceAndCannotBePlayed()
    {
        var track = await _engine.PrepareAsync(RampOpener());

        track.Dispose();

        Assert.True(track.IsDone);
        Assert.True(_sources[0].IsDisposed);
        Assert.Throws<InvalidOperationException>(() => _engine.Play(track));
    }

    [Fact]
    public async Task Track_DisposedWhilePlaying_StopsEngine()
    {
        var track = await PrepareAndPlayAsync(RampOpener());

        track.Dispose();

        Assert.Null(_engine.CurrentTrack);
        Assert.Equal(AudioEngineState.Stopped, _engine.State);
        Assert.True(_sources[0].IsDisposed);
    }

    [Fact]
    public async Task DeviceLost_RecreatesOutputAndContinuesSeamlessly()
    {
        var track = await PrepareAndPlayAsync(RampOpener());
        ReadOutput(Rate / 10);

        _factory.Current.FailDevice(Marshal.GetExceptionForHR(AudioDeviceInvalidated));
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(2, _factory.Created.Count);
        Assert.Equal(AudioOutputState.Playing, _engine.OutputState);
        Assert.Equal(1, _engine.OutputRecoveryCount);

        var start = _outputFrames;
        var output = ReadOutput(BlockFrames);
        Assert.Equal(Ramp(start - LimiterLatency), output[0]);
        Assert.Equal(TimeSpan.FromSeconds(0.11), track.Position);
    }

    [Fact]
    public async Task WholeChain_DuringCrossfade_DoesNotAllocate()
    {
        await PrepareAndPlayAsync(RampOpener());
        ReadOutput(Rate / 10);
        var second = await _engine.PrepareAsync(RampOpener());
        WaitBuffered(second, PlayableBuffer);
        _engine.Play(second);

        var source = _factory.Current.Source!;
        var bytes = new byte[BlockFrames * 2 * sizeof(float)];

        // Ceo merni deo pada u pretapanje od 30 blokova: oba deck-a se čitaju, oba fade-a rade.
        var allocated = Allocations.Measure(_ => source.Read(bytes, 0, bytes.Length), CrossfadeWarmupBlocks, CrossfadeMeasuredBlocks);

        Assert.Equal(0, allocated);
        Assert.Equal(0, _engine.UnderrunCount);
    }

    [Fact]
    public async Task Dispose_ClosesAllTracksAndOutput()
    {
        var playing = await PrepareAndPlayAsync(RampOpener());
        var prepared = await _engine.PrepareAsync(RampOpener());
        var output = _factory.Current;

        _engine.Dispose();

        Assert.True(playing.IsDone);
        Assert.True(prepared.IsDone);
        Assert.All(_sources, source => Assert.True(source.IsDisposed));
        Assert.True(output.IsDisposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => _engine.PrepareAsync(RampOpener()));
    }

    [Fact]
    public void Options_OutOfRange_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioEngineOptions { ManualFadeDuration = TimeSpan.FromSeconds(3) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioEngineOptions { PauseFadeDuration = TimeSpan.FromSeconds(-1) });
        Assert.Throws<ArgumentNullException>(() => new AudioEngineOptions { Deck = null! });
    }

    private static float Ramp(long frame) => (float)(frame * Scale);

    private static void WaitBuffered(EngineTrack track, TimeSpan duration) =>
        WaitUntil(() => track.BufferedDuration >= duration);

    private static void WaitUntil(Func<bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(stopwatch.Elapsed < Timeout, "Uslov nije ispunjen na vreme.");
            Thread.Sleep(1);
        }
    }

    [Fact]
    public void ReadSpectrum_WhenStopped_ReturnsFalseAndZeros()
    {
        var bands = Enumerable.Repeat(0.5f, 19).ToArray();
        var waveform = Enumerable.Repeat(0.5f, 76).ToArray();

        Assert.False(_engine.ReadSpectrum(bands));
        Assert.False(_engine.ReadWaveform(waveform));
        Assert.All(bands, level => Assert.Equal(0f, level));
        Assert.All(waveform, sample => Assert.Equal(0f, sample));
    }

    // Vizuelizacija vidi zvuk pre glasnoće: i utišan slajderom, sinus od 1 kHz pali svoj opseg.
    [Fact]
    public async Task ReadSpectrum_WhilePlayingSine_ShowsItsBandRegardlessOfVolume()
    {
        await PrepareAndPlayAsync(Register(() => TestWaveStream.Sine(Rate, 2, LongTrackFrames, 1_000, 0.5)));
        _engine.Volume = 0f;
        ReadOutput(Rate / 2);

        var bands = new float[19];
        var waveform = new float[76];

        Assert.True(_engine.ReadSpectrum(bands));
        Assert.Equal(SpectrumAnalyzerTests.ExpectedBand(1_000), Array.IndexOf(bands, bands.Max()));
        Assert.True(bands.Max() > 0.8f);
        Assert.True(_engine.ReadWaveform(waveform));
        Assert.InRange(waveform.Max(), 0.3f, 0.5f);
        Assert.InRange(waveform.Min(), -0.5f, -0.3f);
    }

    private async Task<EngineTrack> PrepareAndPlayAsync(AudioSourceOpener opener)
    {
        var track = await _engine.PrepareAsync(opener);
        WaitBuffered(track, PlayableBuffer);
        _engine.Play(track);
        return track;
    }

    private AudioSourceOpener RampOpener(long frames = LongTrackFrames, Func<int, ManualResetEventSlim?>? gateForCall = null)
    {
        var calls = 0;
        return Register(() => TestWaveStream.Ramp(Rate, frames, Scale, gateForCall?.Invoke(calls++)));
    }

    /// <summary>Pamti svaki otvoren izvor, da test proveri da je zatvoren.</summary>
    private AudioSourceOpener Register(Func<TestWaveStream> open) => () =>
    {
        var source = open();
        lock (_sources)
        {
            _sources.Add(source);
        }

        return source;
    };

    /// <summary>Čita izlaz kao audio nit, u blokovima od 10 ms.</summary>
    private float[] ReadOutput(int frames)
    {
        var source = _factory.Current.Source ?? throw new InvalidOperationException("Izlaz nije inicijalizovan.");
        var result = new float[frames * 2];
        var bytes = new byte[BlockFrames * 2 * sizeof(float)];

        for (var done = 0; done < frames; done += BlockFrames)
        {
            var count = Math.Min(BlockFrames, frames - done) * 2 * sizeof(float);
            Assert.Equal(count, source.Read(bytes, 0, count));
            MemoryMarshal.Cast<byte, float>(bytes.AsSpan(0, count)).CopyTo(result.AsSpan(done * 2));
        }

        _outputFrames += frames;
        return result;
    }

    private ManualResetEventSlim CreateGate()
    {
        var gate = new ManualResetEventSlim(initialState: false);
        _gates.Add(gate);
        return gate;
    }
}
