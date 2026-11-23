using System.Diagnostics;
using VukinamP.Video.Decoding;
using VukinamP.Video.Frames;
using VukinamP.Video.Playback;

namespace VukinamP.Tests.Video;

public sealed class VideoDecoderTests
{
    private static readonly TimeSpan FrameDuration = TimeSpan.FromMilliseconds(40);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(200);

    [Fact]
    public void GetFrame_ShowsLatestFrameThatStartsByTheTime()
    {
        var source = new FakeVideoSource(100, FrameDuration);
        using var decoder = new VideoDecoder(source);

        var frame = WaitForFrame(decoder, TimeSpan.FromMilliseconds(500), frame => FakeVideoSource.IndexOf(frame) == 12);

        Assert.Equal(TimeSpan.FromMilliseconds(480), frame.Timestamp);
        Assert.Empty(source.Seeks);
    }

    [Fact]
    public void Decoder_KeepsOnlyQueueCapacityFramesAhead()
    {
        var source = new FakeVideoSource(100, FrameDuration);
        using var decoder = new VideoDecoder(source, options: new VideoDecoderOptions { QueueCapacity = 3 });

        WaitForFrame(decoder, TimeSpan.Zero, frame => FakeVideoSource.IndexOf(frame) == 0);
        Thread.Sleep(SettleTime);
        decoder.GetFrame(TimeSpan.Zero);

        Assert.Equal(3, decoder.QueuedCount);
        Assert.InRange(source.CopiedCount, 4, 5);
    }

    [Fact]
    public void Pause_SameTimeKeepsSameFrame()
    {
        var source = new FakeVideoSource(100, FrameDuration);
        using var decoder = new VideoDecoder(source);
        var time = TimeSpan.FromMilliseconds(200);

        var first = WaitForFrame(decoder, time, frame => FakeVideoSource.IndexOf(frame) == 5);
        Thread.Sleep(SettleTime);

        Assert.Same(first, decoder.GetFrame(time));
    }

    [Fact]
    public void BackwardJump_SeeksAndShowsEarlierFrame()
    {
        var source = new FakeVideoSource(100, FrameDuration);
        using var decoder = new VideoDecoder(source);
        WaitForFrame(decoder, TimeSpan.FromMilliseconds(800), frame => FakeVideoSource.IndexOf(frame) == 20);

        var frame = WaitForFrame(decoder, TimeSpan.FromMilliseconds(130), frame => FakeVideoSource.IndexOf(frame) == 3);

        Assert.Equal(TimeSpan.FromMilliseconds(120), frame.Timestamp);
        Assert.Equal([TimeSpan.FromMilliseconds(130)], source.Seeks);
        Assert.Equal(1, decoder.SeekCount);
    }

    [Fact]
    public void SmallBackwardStep_WithinTolerance_DoesNotSeek()
    {
        var source = new FakeVideoSource(100, FrameDuration);
        using var decoder = new VideoDecoder(source);
        var shown = WaitForFrame(decoder, TimeSpan.FromMilliseconds(400), frame => FakeVideoSource.IndexOf(frame) == 10);

        var frame = decoder.GetFrame(TimeSpan.FromMilliseconds(350));
        Thread.Sleep(SettleTime);

        Assert.Same(shown, frame);
        Assert.Empty(source.Seeks);
    }

    [Fact]
    public void FarForwardJump_Seeks_NearJump_DecodesOnAndSkipsLateFrames()
    {
        var source = new FakeVideoSource(500, FrameDuration);
        using var decoder = new VideoDecoder(source);
        WaitForFrame(decoder, TimeSpan.Zero, frame => FakeVideoSource.IndexOf(frame) == 0);

        // 0,6 s napred: ispod praga od 1 s, dekoduje se redom, a slike koje kasne se ne kopiraju.
        WaitForFrame(decoder, TimeSpan.FromMilliseconds(600), frame => FakeVideoSource.IndexOf(frame) == 15);
        Assert.Empty(source.Seeks);
        Assert.True(source.CopiedCount < 15);

        // 10 s napred: premotavanje.
        var frame = WaitForFrame(decoder, TimeSpan.FromSeconds(10), frame => FakeVideoSource.IndexOf(frame) == 250);
        Assert.Equal(TimeSpan.FromSeconds(10), frame.Timestamp);
        Assert.Equal([TimeSpan.FromSeconds(10)], source.Seeks);
    }

    [Fact]
    public void StartTime_SeeksBeforeFirstFrame()
    {
        var source = new FakeVideoSource(500, FrameDuration);
        using var decoder = new VideoDecoder(source, startTime: TimeSpan.FromSeconds(8));

        var frame = WaitForFrame(decoder, TimeSpan.FromSeconds(8), frame => FakeVideoSource.IndexOf(frame) == 200);

        Assert.Equal([TimeSpan.FromSeconds(8)], source.Seeks);
        Assert.Equal(TimeSpan.FromSeconds(8), frame.Timestamp);
    }

    [Fact]
    public void VideoStartingLate_DoesNotSeekForTheGap()
    {
        var source = new FakeVideoSource(50, FrameDuration, firstFrame: TimeSpan.FromSeconds(2));
        using var decoder = new VideoDecoder(source);

        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < SettleTime)
        {
            Assert.Null(decoder.GetFrame(TimeSpan.Zero));
            Thread.Sleep(5);
        }

        Assert.Empty(source.Seeks);
        var frame = WaitForFrame(decoder, TimeSpan.FromSeconds(2.01), frame => FakeVideoSource.IndexOf(frame) == 0);
        Assert.Equal(TimeSpan.FromSeconds(2), frame.Timestamp);
    }

    [Fact]
    public void EndOfVideo_KeepsLastFrame_WithoutSeekingAgain()
    {
        var source = new FakeVideoSource(10, FrameDuration);
        using var decoder = new VideoDecoder(source);

        var last = WaitForFrame(decoder, TimeSpan.FromMilliseconds(380), frame => FakeVideoSource.IndexOf(frame) == 9);
        WaitUntil(() => decoder.IsEndOfStream);

        // Zvuk je duži od slike: vreme ide dalje, slika stoji na poslednjoj, bez premotavanja.
        for (var milliseconds = 600; milliseconds < 4000; milliseconds += 400)
        {
            Assert.Same(last, decoder.GetFrame(TimeSpan.FromMilliseconds(milliseconds)));
            Thread.Sleep(10);
        }

        Assert.Empty(source.Seeks);
    }

    [Fact]
    public void SourceError_StopsDecoding_KeepsLastFrame()
    {
        var source = new FakeVideoSource(100, FrameDuration) { FailAfterReads = 3 };
        using var decoder = new VideoDecoder(source);

        // Prikaz troši slike 0–2, pa dekoder čita dalje i puca.
        var time = TimeSpan.FromMilliseconds(100);
        WaitUntil(() => decoder.GetFrame(time) is not null && decoder.Error is not null && source.IsDisposed);
        var frame = decoder.GetFrame(time);

        Assert.IsType<InvalidOperationException>(decoder.Error);
        Assert.NotNull(frame);
        Assert.Equal(2, FakeVideoSource.IndexOf(frame));
        Assert.True(source.IsDisposed);
    }

    [Fact]
    public void Dispose_ClosesSource()
    {
        var source = new FakeVideoSource(100, FrameDuration);
        var decoder = new VideoDecoder(source);

        decoder.Dispose();

        Assert.True(source.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => decoder.GetFrame(TimeSpan.Zero));
    }

    [Fact]
    public void Options_RejectInvalidValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new VideoDecoderOptions { QueueCapacity = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new VideoDecoderOptions { QueueCapacity = 17 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new VideoDecoderOptions { SeekAheadThreshold = TimeSpan.Zero });
        Assert.Throws<ArgumentOutOfRangeException>(() => new VideoDecoderOptions { BackwardTolerance = TimeSpan.FromTicks(-1) });
    }

    internal static VideoFrame WaitForFrame(VideoDecoder decoder, TimeSpan time, Func<VideoFrame, bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < WaitTimeout)
        {
            if (decoder.GetFrame(time) is { } frame && condition(frame))
            {
                return frame;
            }

            Thread.Sleep(2);
        }

        var shown = decoder.GetFrame(time);
        throw new TimeoutException($"Slika nije stigla za {time}; prikazana je {shown?.Timestamp}, greška: {decoder.Error?.Message}.");
    }

    private static void WaitUntil(Func<bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed > WaitTimeout)
            {
                throw new TimeoutException("Uslov nije ispunjen.");
            }

            Thread.Sleep(2);
        }
    }
}
