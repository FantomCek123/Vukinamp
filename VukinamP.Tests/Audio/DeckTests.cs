using System.Diagnostics;
using VukinamP.Audio.Decks;
using VukinamP.Audio.Decoding;
using VukinamP.Audio.Formats;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Audio;

public sealed class DeckTests : IDisposable
{
    private const int MixRate = 48_000;
    private const int CdRate = 44_100;
    private const int Stereo = 2;

    // Jedan blok audio niti: 10 ms na 48 kHz, stereo.
    private const int BlockSamples = 960;
    private const int BlockFrames = BlockSamples / Stereo;

    // Komad dekodera (100 ms); pun bafer je za najviše toliko manji od kapaciteta.
    private const int DecodeChunkFrames = MixRate / 10;

    // Kašnjenje sinc filtera odnese nekoliko desetina okvira na kraju.
    private const int ResampledFrameTolerance = 64;

    // 16-bitni uzorak pretvoren u float je tačan do pola koraka kvantizacije.
    private const float PcmTolerance = 1f / short.MaxValue;

    private const int AllocationIterations = 50;
    private const int AllocationWarmupReads = 1;

    // Zagrevanje i najviše tri merenja (vidi Allocations.Measure); toliko blokova mora da bude u baferu.
    private const int MaxAllocationReads = AllocationWarmupReads + (3 * AllocationIterations);

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(200);
    private static readonly DeckOptions SmallBuffer = new() { BufferDuration = TimeSpan.FromSeconds(1) };

    private readonly TempDirectory _directory = new();
    private readonly List<Deck> _decks = [];
    private readonly List<ManualResetEventSlim> _gates = [];

    public void Dispose()
    {
        // Kapije se otvaraju pre zatvaranja deck-ova, da dekoder nit ne ostane da čeka.
        foreach (var gate in _gates)
        {
            gate.Set();
        }

        foreach (var deck in _decks)
        {
            deck.Dispose();
        }

        foreach (var gate in _gates)
        {
            gate.Dispose();
        }

        _directory.Dispose();
    }

    [Fact]
    public void New_IsNotStartedAndReportsFormat()
    {
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate));

        Assert.False(deck.IsStarted);
        Assert.False(deck.IsReady);
        Assert.False(deck.IsDecodingComplete);
        Assert.False(deck.IsFinished);
        Assert.True(MixFormat.IsMixFormat(deck.WaveFormat));
        Assert.Equal(MixRate, deck.WaveFormat.SampleRate);
        Assert.Equal(TimeSpan.FromSeconds(1), deck.ReportedDuration);
        Assert.Equal(TimeSpan.Zero, deck.Position);
    }

    [Fact]
    public void Read_StereoSourceAtMixRate_ReturnsExactSamplesThroughSmallBuffer()
    {
        // 2,5 s kroz bafer od 1 s: dekoder mora više puta da dopuni bafer i pređe preko kraja niza.
        const int Frames = (MixRate * 5) / 2;
        var source = TestWaveStream.Counter(MixRate, Stereo, Frames);
        var deck = CreateDeck(source, SmallBuffer);
        deck.Start();

        var output = ReadAll(deck);

        Assert.Equal(Frames * Stereo, output.Length);
        for (var i = 0; i < output.Length; i++)
        {
            Assert.Equal(i, output[i]);
        }

        Assert.True(deck.IsFinished);
        Assert.Equal(0, deck.UnderrunCount);
        Assert.Equal(Frames, deck.FramesRead);
        Assert.Equal(Frames, deck.FramesDecoded);
        Assert.Equal(TimeSpan.FromSeconds(2.5), deck.Position);
        Assert.Null(deck.Error);
    }

    [Fact]
    public void Read_DecodesOnDecoderThread()
    {
        var source = TestWaveStream.Counter(MixRate, Stereo, MixRate);
        var deck = CreateDeck(source);
        deck.Start();

        ReadAll(deck);

        Assert.Equal("VukinamP deck decoder", source.LastReadThreadName);
    }

    [Fact]
    public async Task Start_LongSource_FillsBufferOnlyUpToCapacity()
    {
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate * 60L), SmallBuffer);
        deck.Start();
        await deck.Ready.WaitAsync(Timeout);

        WaitUntil(() => deck.BufferedFrames > MixRate - DecodeChunkFrames);
        Thread.Sleep(SettleTime);

        Assert.InRange(deck.FramesDecoded, MixRate - DecodeChunkFrames + 1, MixRate);
        Assert.Equal(deck.FramesDecoded, deck.BufferedFrames);
        Assert.False(deck.IsDecodingComplete);
        Assert.Null(deck.RemainingFrames);
    }

    [Fact]
    public async Task Ready_WaitsForPrefill()
    {
        var gate = CreateGate();
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate * 10L, gate));
        deck.Start();

        Thread.Sleep(SettleTime);
        Assert.False(deck.Ready.IsCompleted);
        Assert.False(deck.IsReady);

        gate.Set();
        await deck.Ready.WaitAsync(Timeout);

        Assert.True(deck.IsReady);
        Assert.True(deck.BufferedDuration >= DeckOptions.DefaultPrefillDuration);
    }

    [Fact]
    public void Read_WhileSourceIsBlocked_ReturnsSilenceAndCountsUnderrunWithoutWaiting()
    {
        var gate = CreateGate();
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate * 10L, gate));
        deck.Start();

        var buffer = Enumerable.Repeat(1f, BlockSamples).ToArray();
        var stopwatch = Stopwatch.StartNew();
        var read = deck.Read(buffer, 0, BlockSamples);
        for (var i = 1; i < 100; i++)
        {
            deck.Read(buffer, 0, BlockSamples);
        }

        stopwatch.Stop();

        Assert.Equal(BlockSamples, read);
        Assert.All(buffer, sample => Assert.Equal(0f, sample));
        Assert.Equal(100, deck.UnderrunCount);
        Assert.Equal(0, deck.FramesRead);
        Assert.False(deck.IsFinished);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Read_BeforeStart_ReturnsSilence()
    {
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate));
        var buffer = Enumerable.Repeat(1f, BlockSamples).ToArray();

        Assert.Equal(BlockSamples, deck.Read(buffer, 0, BlockSamples));
        Assert.All(buffer, sample => Assert.Equal(0f, sample));
        Assert.False(deck.IsFinished);
    }

    [Fact]
    public void RemainingFrames_ShortSource_IsExactOnceDecoded()
    {
        const int Frames = MixRate / 2;
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, Frames));
        deck.Start();

        WaitUntil(() => deck.IsDecodingComplete);
        Assert.Equal(Frames, deck.RemainingFrames);

        var buffer = new float[BlockSamples];
        deck.Read(buffer, 0, BlockSamples);

        Assert.Equal(Frames - BlockFrames, deck.RemainingFrames);
    }

    [Fact]
    public void Read_AfterEnd_ReturnsShortCountThenZeroAndMarksFinished()
    {
        const int Frames = BlockFrames + 100;
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, Frames));
        deck.Start();
        WaitUntil(() => deck.IsDecodingComplete);

        var buffer = new float[BlockSamples];

        Assert.Equal(BlockSamples, deck.Read(buffer, 0, BlockSamples));
        Assert.False(deck.IsFinished);
        Assert.Equal(100 * Stereo, deck.Read(buffer, 0, BlockSamples));
        Assert.True(deck.IsFinished);
        Assert.Equal(0, deck.Read(buffer, 0, BlockSamples));
        Assert.Equal(0, deck.UnderrunCount);
    }

    [Fact]
    public void Read_OddCount_ReadsOnlyWholeFrames()
    {
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate));
        deck.Start();
        WaitUntil(() => deck.IsDecodingComplete);

        var buffer = new float[5];
        Assert.Equal(5, deck.Read(buffer, 0, 5));
        Assert.Equal([0f, 1f, 2f, 3f, 0f], buffer);

        Assert.Equal(2, deck.Read(buffer, 0, 2));
        Assert.Equal(4f, buffer[0]);
        Assert.Equal(5f, buffer[1]);
    }

    [Fact]
    public void StartPosition_StartsFromThatFrameAndPositionFollows()
    {
        var start = TimeSpan.FromMilliseconds(250);
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate), startPosition: start);
        deck.Start();
        WaitUntil(() => deck.IsDecodingComplete);

        var buffer = new float[BlockSamples];
        deck.Read(buffer, 0, BlockSamples);

        const int StartFrame = MixRate / 4;
        Assert.Equal(StartFrame, deck.StartFrame);
        Assert.Equal(start, deck.StartPosition);
        Assert.Equal(StartFrame * Stereo, buffer[0]);
        Assert.Equal(start + TimeSpan.FromMilliseconds(10), deck.Position);
        Assert.Equal(MixRate - StartFrame, deck.FramesDecoded);
    }

    [Fact]
    public void Read_MonoSourceAtCdRate_OutputsStereoAtMixRate()
    {
        const double Amplitude = 0.5;
        var deck = CreateDeck(TestWaveStream.Sine(CdRate, 1, CdRate, 1_000, Amplitude));
        deck.Start();

        var output = ReadAll(deck);

        Assert.InRange(output.Length / Stereo, MixRate - ResampledFrameTolerance, MixRate);
        for (var frame = 0; frame < output.Length / Stereo; frame++)
        {
            Assert.Equal(output[frame * Stereo], output[(frame * Stereo) + 1]);
        }

        Assert.InRange(output.Max(), Amplitude * 0.98, Amplitude * 1.02);
    }

    [Fact]
    public void DecoderError_PlaysDecodedAudioToTheEndAndReportsError()
    {
        const int FramesBeforeFailure = MixRate / 2;
        var source = new TestWaveStream(MixRate, Stereo, MixRate * 10L, (frame, channel) => (frame * Stereo) + channel)
        {
            FailAfterFrames = FramesBeforeFailure,
        };
        var deck = CreateDeck(source);
        deck.Start();

        var output = ReadAll(deck);

        Assert.Equal(FramesBeforeFailure * Stereo, output.Length);
        Assert.IsType<IOException>(deck.Error);
        Assert.True(deck.IsDecodingComplete);
        Assert.True(deck.IsFinished);
        Assert.True(deck.Ready.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task DecoderError_BeforeAnyAudio_CompletesReadyWithError()
    {
        var source = new TestWaveStream(MixRate, Stereo, MixRate, (_, _) => 0f) { FailAfterFrames = 0 };
        var deck = CreateDeck(source);
        deck.Start();

        await deck.Ready.WaitAsync(Timeout);

        Assert.IsType<IOException>(deck.Error);
        Assert.Equal(0, deck.RemainingFrames);
    }

    [Fact]
    public void EndOfSource_ClosesSourceWithoutDispose()
    {
        var source = TestWaveStream.Counter(MixRate, Stereo, MixRate / 10);
        var deck = CreateDeck(source);
        deck.Start();

        WaitUntil(() => source.IsDisposed);

        Assert.True(deck.IsDecodingComplete);
    }

    [Fact]
    public async Task Dispose_StopsDecoderClosesSourceAndEndsReading()
    {
        var source = TestWaveStream.Counter(MixRate, Stereo, MixRate * 60L);
        var deck = CreateDeck(source);
        deck.Start();
        await deck.Ready.WaitAsync(Timeout);

        deck.Dispose();

        Assert.True(source.IsDisposed);
        Assert.Equal(0, deck.Read(new float[BlockSamples], 0, BlockSamples));
        Assert.True(deck.IsFinished);
        Assert.False(deck.IsDecodingComplete);
    }

    [Fact]
    public void Dispose_BeforeStart_ClosesSourceAndCompletesReady()
    {
        var source = TestWaveStream.Counter(MixRate, Stereo, MixRate);
        var deck = CreateDeck(source);

        deck.Dispose();
        deck.Dispose();

        Assert.True(source.IsDisposed);
        Assert.True(deck.Ready.IsCompletedSuccessfully);
        Assert.Throws<ObjectDisposedException>(deck.Start);
    }

    [Fact]
    public void Dispose_WhileSourceIsBlocked_ReturnsAndSourceClosesWhenReadEnds()
    {
        var gate = CreateGate();
        var source = TestWaveStream.Counter(MixRate, Stereo, MixRate * 10L, gate);
        var deck = CreateDeck(source);
        deck.Start();
        Thread.Sleep(SettleTime);

        var stopwatch = Stopwatch.StartNew();
        deck.Dispose();
        stopwatch.Stop();

        Assert.True(stopwatch.Elapsed < Timeout);
        Assert.False(source.IsDisposed);

        gate.Set();
        WaitUntil(() => source.IsDisposed);
    }

    [Fact]
    public void Start_Twice_StartsOneDecoder()
    {
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate));

        deck.Start();
        deck.Start();

        Assert.True(deck.IsStarted);
        Assert.Equal(MixRate * Stereo, ReadAll(deck).Length);
    }

    [Theory]
    [InlineData(MixFormat.MinSampleRate - 1)]
    [InlineData(MixFormat.MaxSampleRate + 1)]
    public void Constructor_SampleRateOutOfRange_ThrowsAndClosesSource(int sampleRate)
    {
        var source = TestWaveStream.Counter(MixRate, Stereo, MixRate);

        Assert.Throws<ArgumentOutOfRangeException>(() => new Deck(source, sampleRate));
        Assert.True(source.IsDisposed);
    }

    [Fact]
    public void Constructor_NegativeStartPosition_ThrowsAndClosesSource()
    {
        var source = TestWaveStream.Counter(MixRate, Stereo, MixRate);

        Assert.Throws<ArgumentOutOfRangeException>(() => new Deck(source, MixRate, startPosition: TimeSpan.FromSeconds(-1)));
        Assert.True(source.IsDisposed);
    }

    [Fact]
    public void Constructor_StartPositionOnNonSeekableSource_ThrowsAndClosesSource()
    {
        var source = new TestWaveStream(MixRate, Stereo, MixRate, (_, _) => 0f) { Seekable = false };

        Assert.Throws<ArgumentException>(() => new Deck(source, MixRate, startPosition: TimeSpan.FromSeconds(1)));
        Assert.True(source.IsDisposed);
    }

    [Fact]
    public void Constructor_NullSource_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new Deck(null!, MixRate));

    [Fact]
    public void Read_WavFile_ReturnsExactSamples()
    {
        var path = _directory.Combine("signal.wav");
        AudioTestFiles.WriteWav(path);
        var deck = CreateDeck(AudioFileOpener.Open(path), sampleRate: AudioTestFiles.SampleRate);
        deck.Start();

        var output = ReadAll(deck);
        var expected = AudioTestFiles.CreateSignal();

        Assert.Equal(expected.Length, output.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal((float)expected[i] / (short.MaxValue + 1), output[i], PcmTolerance);
        }

        Assert.Null(deck.Error);
    }

    [Fact]
    public void Read_FlacFileAtOtherRate_ResamplesToMixRate()
    {
        var path = _directory.Combine("signal.flac");
        AudioTestFiles.WriteFlac(path);
        var deck = CreateDeck(AudioFileOpener.Open(path));
        deck.Start();

        var output = ReadAll(deck);
        var expectedFrames = (int)(MixRate * AudioTestFiles.Duration.TotalSeconds);

        Assert.InRange(output.Length / Stereo, expectedFrames - ResampledFrameTolerance, expectedFrames);
        Assert.Null(deck.Error);
    }

    [Fact]
    public async Task Read_WithBufferedAudio_DoesNotAllocate()
    {
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate * 10L));
        deck.Start();
        await deck.Ready.WaitAsync(Timeout);
        WaitUntil(() => deck.BufferedFrames >= MaxAllocationReads * BlockFrames);

        var allocated = MeasureReadAllocations(deck);

        Assert.Equal(0, allocated);
        Assert.Equal(0, deck.UnderrunCount);
    }

    [Fact]
    public void Read_OnUnderrun_DoesNotAllocate()
    {
        var gate = CreateGate();
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, MixRate * 10L, gate));
        deck.Start();

        var allocated = MeasureReadAllocations(deck);

        Assert.Equal(0, allocated);
        Assert.True(deck.UnderrunCount > AllocationIterations);
    }

    [Fact]
    public void Read_AtEnd_DoesNotAllocate()
    {
        var deck = CreateDeck(TestWaveStream.Counter(MixRate, Stereo, BlockFrames / 2));
        deck.Start();
        WaitUntil(() => deck.IsDecodingComplete);

        var allocated = MeasureReadAllocations(deck);

        Assert.Equal(0, allocated);
        Assert.True(deck.IsFinished);
    }

    private static long MeasureReadAllocations(Deck deck)
    {
        var buffer = new float[BlockSamples];
        return Allocations.Measure(_ => deck.Read(buffer, 0, BlockSamples), AllocationWarmupReads, AllocationIterations);
    }

    /// <summary>Čita do kraja kao audio nit koja nikad ne zatekne prazan bafer (traži samo ono što je spremno).</summary>
    private static float[] ReadAll(Deck deck)
    {
        var result = new List<float>();
        var buffer = new float[BlockSamples];
        var stopwatch = Stopwatch.StartNew();

        while (true)
        {
            var complete = deck.IsDecodingComplete;
            var available = deck.BufferedFrames * Stereo;

            if (!complete && available < Stereo)
            {
                Assert.True(stopwatch.Elapsed < Timeout, "Deck nije dekodovao na vreme.");
                Thread.Sleep(1);
                continue;
            }

            var count = complete ? BlockSamples : (int)Math.Min(BlockSamples, available);
            var read = deck.Read(buffer, 0, count);
            result.AddRange(buffer.AsSpan(0, read));

            if (read < count)
            {
                break;
            }
        }

        Assert.Equal(0, deck.UnderrunCount);
        return [.. result];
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

    private Deck CreateDeck(
        NAudio.Wave.WaveStream source,
        DeckOptions? options = null,
        TimeSpan startPosition = default,
        int sampleRate = MixRate)
    {
        var deck = new Deck(source, sampleRate, options, startPosition);
        _decks.Add(deck);
        return deck;
    }

    private ManualResetEventSlim CreateGate()
    {
        var gate = new ManualResetEventSlim(initialState: false);
        _gates.Add(gate);
        return gate;
    }
}
