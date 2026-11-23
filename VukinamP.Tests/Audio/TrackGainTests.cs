using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Audio.Dsp;
using VukinamP.Audio.Engine;
using VukinamP.Audio.Mixing;
using VukinamP.Core.Engine;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Pojačanje pesme (normalizacija) u mikseru i engine-u: važi odmah dok se pesma ne čuje, menja se glatko dok svira,
/// ostaje posle seek-a i primenjuje se pre fade-ova. Engine sa lažnim izlazom, test čita lanac kao audio nit.
/// </summary>
public sealed class TrackGainTests : IDisposable
{
    private const int Rate = 48_000;
    private const int BlockFrames = 480;
    private const int BlockSamples = BlockFrames * 2;
    private const int LimiterLatency = 239;
    private const int ManualFadeFrames = Rate * 3 / 10;
    private const int PauseFadeFrames = Rate * 15 / 100;
    private const int AllocationIterations = 200;
    private const float Tolerance = 1e-5f;

    // −6,0206 dB je pola amplitude, −12,0412 dB četvrtina.
    private const double Half = -6.020599913279624;
    private const double Quarter = -12.041199826559248;

    private const float Level = 0.1f;

    private static readonly TimeSpan Ramp = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PlayableBuffer = TimeSpan.FromSeconds(1);

    private readonly FakeTimeProvider _time = new();
    private readonly FakeAudioOutputFactory _factory = new();
    private readonly AudioEngine _engine;

    public TrackGainTests()
    {
        _engine = new AudioEngine(_factory, _time, new AudioEngineOptions { TrackGainRampDuration = Ramp });
    }

    public void Dispose() => _engine.Dispose();

    [Fact]
    public void MixerInput_TrackGain_IsAppliedTogetherWithFade()
    {
        var mixer = new AudioMixer(Rate);
        mixer.Add(new MixerInput(new ConstantSampleProvider(0.25f), initialGain: 0.5f, trackGain: 2f));
        var buffer = new float[BlockSamples];

        mixer.Read(buffer, 0, buffer.Length);

        Assert.All(buffer, sample => Assert.Equal(0.25f, sample, Tolerance));
    }

    [Fact]
    public void MixerInput_TrackGainRamp_DoesNotAllocate()
    {
        var mixer = new AudioMixer(Rate);
        var input = new MixerInput(new ConstantSampleProvider(0.25f));
        mixer.Add(input);
        var buffer = new float[BlockSamples];

        var allocated = Allocations.Measure(
            i =>
            {
                input.TrackGain.FadeTo(i % 2 == 0 ? 2f : 0.5f, BlockFrames / 2);
                mixer.Read(buffer, 0, BlockSamples);
            },
            AllocationIterations,
            AllocationIterations);

        Assert.Equal(0, allocated);
    }

    [Fact]
    public async Task SetTrackGain_BeforePlay_AppliesFromFirstSample()
    {
        var track = await PrepareAsync(Level);

        _engine.SetTrackGain(track, Half);
        _engine.Play(track);
        var output = ReadOutput(Rate / 10);

        Assert.Equal(Half, track.GainDecibels);
        for (var frame = LimiterLatency; frame < Rate / 10; frame++)
        {
            Assert.Equal(Level / 2, output[frame * 2], Tolerance);
            Assert.Equal(Level / 2, output[(frame * 2) + 1], Tolerance);
        }
    }

    [Fact]
    public async Task SetTrackGain_WhilePlaying_ChangesSmoothlyOverRamp()
    {
        var track = await PrepareAsync(Level);
        _engine.Play(track);
        ReadOutput(Rate / 10);

        _engine.SetTrackGain(track, Half);
        var output = ReadOutput(Rate + LimiterLatency + (BlockFrames * 2));

        // Bez skoka: susedni uzorci se razlikuju najviše za nagib kosinusa preko cele rampe.
        for (var frame = 1; frame < output.Length / 2; frame++)
        {
            Assert.True(Math.Abs(output[frame * 2] - output[(frame - 1) * 2]) < 1e-4f, $"Skok na okviru {frame}.");
        }

        Assert.Equal(Level, output[0], Tolerance);
        var middle = output[(LimiterLatency + (Rate / 2)) * 2];
        Assert.InRange(middle, (Level / 2) + 0.005f, Level - 0.005f);
        Assert.Equal(Level / 2, output[^1], Tolerance);
    }

    [Fact]
    public async Task SetTrackGain_Immediate_WhilePlaying_FollowsVolumeSliderWithinMilliseconds()
    {
        var track = await PrepareAsync(Level);
        _engine.Play(track);
        ReadOutput(Rate / 10);

        // Pojačanje koje prati slajder ne čeka rampu od 1 s, nego stiže za nekoliko milisekundi (bez skoka).
        ((IPlaybackEngine)_engine).SetTrackGain(track, Half, immediate: true);
        var rampFrames = (int)(AudioEngine.ImmediateGainRamp.TotalSeconds * Rate);
        var output = ReadOutput(LimiterLatency + rampFrames + (BlockFrames * 2));

        Assert.Equal(Half, track.GainDecibels);
        Assert.Equal(Level / 2, output[^1], Tolerance);
    }

    [Fact]
    public async Task SetTrackGain_ScheduledTrack_AppliesBeforeItStarts()
    {
        // Prva pesma 0,1 kratko, druga 0,4 uz četvrtinu pojačanja: gapless prelaz mora biti ravan, bez rampe na početku druge.
        var first = await PrepareAsync(Level, frames: Rate / 2);
        _engine.Play(first);
        var second = await PrepareAsync(Level * 4);
        _engine.SetTrackGain(second, Quarter);
        _engine.ScheduleNext(second);

        var output = ReadOutput(Rate);

        for (var frame = LimiterLatency; frame < Rate; frame++)
        {
            Assert.Equal(Level, output[frame * 2], Tolerance);
        }

        Assert.Same(second, _engine.CurrentTrack);
    }

    [Fact]
    public async Task SetTrackGain_SurvivesSeek()
    {
        var track = await PrepareAsync(Level);
        _engine.SetTrackGain(track, Half);
        _engine.Play(track);
        ReadOutput(Rate / 10);

        var seek = _engine.SeekAsync(TimeSpan.FromSeconds(5));
        WaitUntil(() => !track.IsSeeking);
        await seek;
        var output = ReadOutput(ManualFadeFrames + LimiterLatency + (BlockFrames * 4));

        Assert.Equal(Level / 2, output[^1], Tolerance);
        Assert.Equal(Level / 2, output[^2], Tolerance);
    }

    [Fact]
    public async Task SetTrackGain_WhilePausedAndSilent_AppliesImmediately()
    {
        var track = await PrepareAsync(Level);
        _engine.Play(track);
        ReadOutput(Rate / 10);
        _engine.Pause();
        ReadOutput(PauseFadeFrames + LimiterLatency + (BlockFrames * 2));

        _engine.SetTrackGain(track, Half);
        _engine.Resume();
        var output = ReadOutput(PauseFadeFrames + LimiterLatency + (BlockFrames * 2));

        // Uz rampu od 1 s bi posle fade-a pauze vrednost bila još blizu 0,1.
        Assert.Equal(Level / 2, output[^1], Tolerance);
    }

    [Fact]
    public async Task SetTrackGain_OutOfRange_Throws()
    {
        var track = await PrepareAsync(Level);

        Assert.Throws<ArgumentOutOfRangeException>(() => _engine.SetTrackGain(track, AudioEngine.MaxTrackGainDecibels + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _engine.SetTrackGain(track, AudioEngine.MinTrackGainDecibels - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _engine.SetTrackGain(track, double.NaN));
        Assert.Equal(0, track.GainDecibels);
    }

    [Fact]
    public async Task SetTrackGain_ReleasedTrack_IsIgnored()
    {
        var track = await PrepareAsync(Level);
        track.Dispose();

        ((IPlaybackEngine)_engine).SetTrackGain(track, Half);

        Assert.True(track.IsDone);
        Assert.Equal(0, track.GainDecibels);
    }

    [Fact]
    public void Options_TrackGainRampOutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioEngineOptions { TrackGainRampDuration = TimeSpan.FromSeconds(-1) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioEngineOptions { TrackGainRampDuration = TimeSpan.FromSeconds(11) });
    }

    [Fact]
    public void Decibels_ConvertBothWays()
    {
        Assert.Equal(1f, Decibels.ToGain(0));
        Assert.Equal(0.5f, Decibels.ToGain(Half), Tolerance);
        Assert.Equal(Quarter, Decibels.FromGain(0.25), 1e-9);
        Assert.Equal(double.NegativeInfinity, Decibels.FromGain(0));
    }

    private static void WaitUntil(Func<bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(stopwatch.Elapsed < Timeout, "Uslov nije ispunjen na vreme.");
            Thread.Sleep(1);
        }
    }

    private async Task<EngineTrack> PrepareAsync(float value, long frames = Rate * 20L)
    {
        var track = await _engine.PrepareAsync(() => new TestWaveStream(Rate, 2, frames, (_, _) => value));
        var buffered = TimeSpan.FromTicks(Math.Min(PlayableBuffer.Ticks, TimeSpan.FromSeconds((double)frames / Rate).Ticks));
        WaitUntil(() => track.BufferedDuration >= buffered);
        return track;
    }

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

        return result;
    }
}
