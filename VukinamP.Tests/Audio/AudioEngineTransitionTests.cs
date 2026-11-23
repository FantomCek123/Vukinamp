using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Audio.Engine;
using VukinamP.Core.Engine;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Zakazana sledeća pesma u engine-u: gapless i crossfade kroz ceo lanac (mikser, pauza, glasnoća, balans, limiter),
/// sa lažnim izlazom koji test čita sam, u blokovima od 10 ms. Prva pesma je rampa (vrednost = okvir · <see cref="Scale"/>),
/// a druga rampa pomerena za <see cref="SecondOffset"/>, pa se iz izlaza tačno vidi koja pesma i koja pozicija svira.
/// </summary>
public sealed class AudioEngineTransitionTests : IDisposable
{
    private const int Rate = 48_000;
    private const double Scale = 1e-6;
    private const float SecondOffset = 0.1f;
    private const int BlockFrames = 480;
    private const long LongTrackFrames = Rate * 20L;

    // Kašnjenje limitera (5 ms − 1 okvir) i ručni fade (300 ms) u okvirima.
    private const int LimiterLatency = 239;
    private const int ManualFadeFrames = Rate * 3 / 10;
    private const int SettleFrames = BlockFrames * 2;

    private const int MeasuredBlocks = 20;
    private const int WarmupBlocks = 5;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PlayableBuffer = TimeSpan.FromSeconds(2);

    private readonly FakeTimeProvider _time = new();
    private readonly FakeAudioOutputFactory _factory = new();
    private readonly List<TestWaveStream> _sources = [];
    private readonly List<EngineTrackStartedEventArgs> _started = [];
    private readonly List<EngineTrackEndedEventArgs> _ended = [];
    private readonly AudioEngine _engine;
    private long _outputFrames;

    public AudioEngineTransitionTests()
    {
        _engine = new AudioEngine(_factory, _time);
        _engine.TrackStarted += (_, e) => _started.Add(e);
        _engine.TrackEnded += (_, e) => _ended.Add(e);
    }

    public void Dispose() => _engine.Dispose();

    [Fact]
    public async Task Gapless_NextTrackContinuesOnExactSample()
    {
        const int FirstFrames = (Rate / 2) + 123;
        _engine.CrossfadeDuration = TimeSpan.Zero;
        var first = await PlayAsync(RampOpener(FirstFrames));
        var second = await ScheduleAsync(RampOpener(LongTrackFrames, SecondOffset));

        Assert.Same(second, _engine.ScheduledTrack);
        var output = ReadOutput(Rate);

        for (var frame = LimiterLatency; frame < Rate; frame++)
        {
            var position = frame - LimiterLatency;
            var expected = position < FirstFrames ? Ramp(position) : Ramp(position - FirstFrames, SecondOffset);
            Assert.Equal(expected, output[frame * 2]);
            Assert.Equal(expected, output[(frame * 2) + 1]);
        }

        Assert.Same(second, _engine.CurrentTrack);
        Assert.Null(_engine.ScheduledTrack);

        _time.Advance(AudioEngine.MaintenanceInterval);

        Assert.Same(second, Assert.Single(_started).Track);
        Assert.Empty(_ended);
        Assert.True(first.IsDone);
        Assert.True(_sources[0].IsDisposed);
        Assert.Equal(AudioEngineState.Playing, _engine.State);
        Assert.Equal(0, _engine.UnderrunCount);
    }

    [Fact]
    public async Task Crossfade_OverlapsEndOfTrackWithStartOfNextAndSwitchesCurrentAtStart()
    {
        const int FirstFrames = Rate;
        const int Overlap = Rate / 10;
        const int StartFrame = FirstFrames - Overlap;
        const float FirstValue = 0.4f;
        const float SecondValue = 0.2f;

        _engine.CrossfadeDuration = TimeSpan.FromMilliseconds(100);
        await PlayAsync(ConstantOpener(FirstValue, FirstFrames));
        var second = await ScheduleAsync(ConstantOpener(SecondValue, LongTrackFrames));

        // Do sredine pretapanja: sledeća pesma je trenutna čim prelaz počne.
        var before = ReadOutput(StartFrame + (Overlap / 2) + LimiterLatency);
        Assert.Same(second, _engine.CurrentTrack);
        _time.Advance(AudioEngine.MaintenanceInterval);
        Assert.Same(second, Assert.Single(_started).Track);

        var after = ReadOutput(Rate / 2);
        float[] output = [.. before, .. after];

        for (var frame = LimiterLatency; frame < (int)_outputFrames; frame++)
        {
            var position = frame - LimiterLatency;
            var actual = output[frame * 2];

            if (position < StartFrame)
            {
                Assert.Equal(FirstValue, actual);
            }
            else if (position < FirstFrames)
            {
                var angle = Math.PI / 2 * (position - StartFrame + 1) / Overlap;
                Assert.Equal((FirstValue * Math.Cos(angle)) + (SecondValue * Math.Sin(angle)), actual, 1e-5);
            }
            else
            {
                Assert.Equal(SecondValue, actual);
            }
        }

        _time.Advance(AudioEngine.MaintenanceInterval);
        Assert.Empty(_ended);
        Assert.Single(_started);
        Assert.True(_sources[0].IsDisposed);
    }

    [Fact]
    public async Task CrossfadeDuration_GivesDeckBufferForWholeTransition()
    {
        _engine.CrossfadeDuration = TimeSpan.FromSeconds(5);

        var track = await _engine.PrepareAsync(RampOpener(LongTrackFrames));

        // Podrazumevani bafer je 3 s; uz crossfade od 5 s dekoder drži bar ceo prelaz.
        WaitUntil(() => track.BufferedDuration >= TimeSpan.FromSeconds(5.5));
        Assert.Equal(TimeSpan.FromSeconds(5), _engine.CrossfadeDuration);
    }

    [Fact]
    public void CrossfadeDuration_OutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _engine.CrossfadeDuration = TimeSpan.FromSeconds(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _engine.CrossfadeDuration = AudioEngineOptions.MaxCrossfadeDuration + TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Unschedule_BeforeStart_KeepsTrackPreparedAndFirstEndsNormally()
    {
        _engine.CrossfadeDuration = TimeSpan.Zero;
        var first = await PlayAsync(RampOpener(Rate / 10));
        var second = await ScheduleAsync(RampOpener(LongTrackFrames, SecondOffset));

        Assert.True(_engine.Unschedule(second));
        Assert.False(_engine.Unschedule(second));
        Assert.Null(_engine.ScheduledTrack);

        var output = ReadOutput(Rate / 5);
        _time.Advance(AudioEngine.MaintenanceInterval);

        Assert.Equal(0f, output[^1]);
        Assert.Same(first, Assert.Single(_ended).Track);
        Assert.Empty(_started);
        Assert.False(second.IsDone);
        Assert.False(_sources[1].IsDisposed);

        _engine.Play(second);
        Assert.Same(second, _engine.CurrentTrack);
    }

    [Fact]
    public async Task Unschedule_AfterTransitionStarted_ReturnsFalseAndTrackIsCurrent()
    {
        _engine.CrossfadeDuration = TimeSpan.Zero;
        await PlayAsync(RampOpener(Rate / 10));
        var second = await ScheduleAsync(RampOpener(LongTrackFrames, SecondOffset));
        ReadOutput(Rate / 5);

        Assert.False(_engine.Unschedule(second));
        Assert.Same(second, _engine.CurrentTrack);
        Assert.False(second.IsDone);
    }

    [Fact]
    public async Task Play_ScheduledTrack_StartsAtOnceWithManualFadeOfCurrent()
    {
        var first = await PlayAsync(RampOpener(LongTrackFrames));
        ReadOutput(Rate / 10);
        var second = await ScheduleAsync(RampOpener(LongTrackFrames, SecondOffset));
        var switchFrame = _outputFrames;

        _engine.Play(second);

        Assert.Same(second, _engine.CurrentTrack);
        Assert.Null(_engine.ScheduledTrack);
        var output = ReadOutput(ManualFadeFrames + LimiterLatency + SettleFrames);
        _time.Advance(AudioEngine.MaintenanceInterval);

        var last = (int)(_outputFrames - switchFrame) - 1;
        Assert.Equal(Ramp(last - LimiterLatency, SecondOffset), output[last * 2]);
        Assert.True(first.IsDone);
        Assert.Empty(_started);
        Assert.Empty(_ended);
    }

    [Fact]
    public async Task Stop_WithScheduledTrack_LeavesItOnlyPrepared()
    {
        _engine.CrossfadeDuration = TimeSpan.Zero;
        await PlayAsync(RampOpener(Rate / 10));
        var second = await ScheduleAsync(RampOpener(LongTrackFrames, SecondOffset));

        _engine.Stop();
        var output = ReadOutput(Rate / 2);
        _time.Advance(AudioEngine.MaintenanceInterval);

        Assert.Null(_engine.ScheduledTrack);
        Assert.Null(_engine.CurrentTrack);
        Assert.Equal(0f, output[^1]);
        Assert.Empty(_started);
        Assert.False(second.IsDone);

        second.Dispose();
        Assert.True(_sources[1].IsDisposed);
    }

    [Fact]
    public async Task ScheduleNext_WithoutCurrentTrack_StartsAtOnceAndRaisesTrackStarted()
    {
        var track = await _engine.PrepareAsync(RampOpener(LongTrackFrames));
        WaitBuffered(track, PlayableBuffer);

        _engine.ScheduleNext(track);

        Assert.Same(track, _engine.CurrentTrack);
        Assert.Equal(AudioEngineState.Playing, _engine.State);
        _time.Advance(AudioEngine.MaintenanceInterval);
        Assert.Same(track, Assert.Single(_started).Track);
    }

    [Fact]
    public async Task ScheduleNext_NewTrack_ReplacesScheduledOneWhichStaysPrepared()
    {
        await PlayAsync(RampOpener(LongTrackFrames));
        var second = await ScheduleAsync(RampOpener(LongTrackFrames));
        var third = await ScheduleAsync(RampOpener(LongTrackFrames));

        Assert.Same(third, _engine.ScheduledTrack);
        Assert.False(second.IsDone);
        Assert.False(_engine.Unschedule(second));
    }

    [Fact]
    public async Task ScheduleNext_ClosedTrack_Throws()
    {
        var track = await _engine.PrepareAsync(RampOpener(LongTrackFrames));
        track.Dispose();

        Assert.Throws<InvalidOperationException>(() => _engine.ScheduleNext(track));
    }

    [Fact]
    public async Task SeekNearEnd_WithScheduledTrack_NextTrackStillFollowsGapless()
    {
        _engine.CrossfadeDuration = TimeSpan.Zero;
        var first = await PlayAsync(RampOpener(LongTrackFrames));
        var second = await ScheduleAsync(RampOpener(LongTrackFrames, SecondOffset));
        ReadOutput(Rate / 10);

        await _engine.SeekAsync(TimeSpan.FromSeconds(19.9)).WaitAsync(Timeout);
        WaitUntil(() => first.RemainingDuration is not null);
        var output = ReadOutput(Rate / 2);
        _time.Advance(AudioEngine.MaintenanceInterval);

        Assert.Same(second, _engine.CurrentTrack);
        Assert.Same(second, Assert.Single(_started).Track);
        Assert.Empty(_ended);
        Assert.True(output[^1] >= SecondOffset);
    }

    [Fact]
    public async Task Dispose_ClosesScheduledTrack()
    {
        await PlayAsync(RampOpener(LongTrackFrames));
        var second = await ScheduleAsync(RampOpener(LongTrackFrames));

        _engine.Dispose();

        Assert.True(second.IsDone);
        Assert.All(_sources, source => Assert.True(source.IsDisposed));
    }

    [Fact]
    public async Task WholeChain_DuringScheduledCrossfade_DoesNotAllocate()
    {
        _engine.CrossfadeDuration = TimeSpan.FromSeconds(1);
        await PlayAsync(ConstantOpener(0.4f, Rate * 2));
        await ScheduleAsync(ConstantOpener(0.2f, LongTrackFrames));
        ReadOutput(Rate + (Rate / 10));

        var source = _factory.Current.Source!;
        var bytes = new byte[BlockFrames * 2 * sizeof(float)];

        // Merni deo pada u pretapanje: oba deck-a se čitaju, oba fade-a pretapanja rade.
        var allocated = Allocations.Measure(_ => source.Read(bytes, 0, bytes.Length), WarmupBlocks, MeasuredBlocks);

        Assert.Equal(0, allocated);
        Assert.Equal(0, _engine.UnderrunCount);
    }

    private static float Ramp(long frame, float offset = 0f) => offset + (float)(frame * Scale);

    private static void WaitBuffered(EngineTrack track, TimeSpan duration) =>
        WaitUntil(() => track.BufferedDuration >= duration || track.RemainingDuration is not null);

    private static void WaitUntil(Func<bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(stopwatch.Elapsed < Timeout, "Uslov nije ispunjen na vreme.");
            Thread.Sleep(1);
        }
    }

    /// <summary>Pušta pesmu kad je dekodovanje gotovo ili je bafer pun, da test ne čita brže od dekodera.</summary>
    private async Task<EngineTrack> PlayAsync(AudioSourceOpener opener)
    {
        var track = await _engine.PrepareAsync(opener);
        WaitBuffered(track, PlayableBuffer);
        _engine.Play(track);
        return track;
    }

    private async Task<EngineTrack> ScheduleAsync(AudioSourceOpener opener)
    {
        var track = await _engine.PrepareAsync(opener);
        WaitBuffered(track, PlayableBuffer);
        _engine.ScheduleNext(track);
        return track;
    }

    private AudioSourceOpener RampOpener(long frames, float offset = 0f) =>
        Register(() => new TestWaveStream(Rate, 2, frames, (frame, _) => Ramp(frame, offset)));

    private AudioSourceOpener ConstantOpener(float value, long frames) =>
        Register(() => new TestWaveStream(Rate, 2, frames, (_, _) => value));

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
}
