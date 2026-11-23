using System.Collections.Concurrent;
using VukinamP.Video.Decoding;
using VukinamP.Video.Frames;

namespace VukinamP.Tests.Video;

/// <summary>
/// Izvor bez dekodera: slike od 4×2 piksela u jednakim razmacima, sa rednim brojem u prvom bajtu. Beleži premotavanja
/// i kopirane slike; može da počne kasnije od nule i da pukne.
/// </summary>
internal sealed class FakeVideoSource : IVideoFrameSource
{
    private const int FrameWidth = 4;
    private const int FrameHeight = 2;

    private readonly int _frameCount;
    private readonly TimeSpan _frameDuration;
    private readonly TimeSpan _firstFrame;
    private int _next;
    private int _copied;

    public FakeVideoSource(int frameCount, TimeSpan frameDuration, TimeSpan firstFrame = default)
    {
        _frameCount = frameCount;
        _frameDuration = frameDuration;
        _firstFrame = firstFrame;
        Info = new VideoStreamInfo(FrameWidth, FrameHeight, 1 / frameDuration.TotalSeconds, 1, firstFrame + (frameDuration * frameCount), "fake", false);
    }

    public VideoStreamInfo Info { get; }

    public ConcurrentQueue<TimeSpan> Seeks { get; } = new();

    /// <summary>Koliko slika je kopirano (nisu preskočene).</summary>
    public int CopiedCount => Volatile.Read(ref _copied);

    /// <summary>Posle ovoliko čitanja izvor baca izuzetak; null nikad.</summary>
    public int? FailAfterReads { get; init; }

    public bool IsDisposed { get; private set; }

    private int _reads;

    public static int IndexOf(VideoFrame frame) => frame.Pixels[0];

    public VideoReadResult ReadFrame(TimeSpan discardBefore, VideoFramePool pool)
    {
        if (FailAfterReads is { } limit && ++_reads > limit)
        {
            throw new InvalidOperationException("Dekoder je pukao.");
        }

        if (_next >= _frameCount)
        {
            return VideoReadResult.EndOfStream;
        }

        var index = _next++;
        var start = _firstFrame + (_frameDuration * index);
        var end = start + _frameDuration;
        if (end <= discardBefore)
        {
            return VideoReadResult.Skipped(start, end);
        }

        var pixels = pool.Rent(FrameWidth * FrameHeight * VideoFrame.BytesPerPixel);
        pixels[0] = (byte)index;
        Interlocked.Increment(ref _copied);
        return VideoReadResult.FromFrame(new VideoFrame(pixels, FrameWidth, FrameHeight, start, _frameDuration));
    }

    // Kao pravi čitač: kreće od "ključne slike" pre pozicije (ovde svake četvrte).
    public void Seek(TimeSpan position)
    {
        Seeks.Enqueue(position);
        var index = (int)Math.Max(0, (position - _firstFrame).Ticks / _frameDuration.Ticks);
        _next = Math.Min(_frameCount, index - (index % 4));
    }

    public void Dispose() => IsDisposed = true;
}
