using VukinamP.Core.Media;
using VukinamP.Video.Decoding;
using VukinamP.Video.Frames;

namespace VukinamP.Tests.Video;

public sealed class MediaFoundationVideoSourceTests : IClassFixture<SyntheticVideoFixture>
{
    private static readonly VideoSourceOptions Software = new() { UseHardwareDecoding = false };

    private readonly SyntheticVideoFixture _fixture;

    public MediaFoundationVideoSourceTests(SyntheticVideoFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void TryOpen_ReadsStreamInfo()
    {
        using var source = MediaFoundationVideoSource.TryOpen(_fixture.VideoPath, Software);

        Assert.NotNull(source);
        Assert.Equal(SyntheticVideoWriter.Width, source.Info.Width);
        Assert.Equal(SyntheticVideoWriter.Height, source.Info.Height);
        Assert.Equal(SyntheticVideoFixture.FramesPerSecond, source.Info.FrameRate, precision: 2);
        Assert.Equal("H.264", source.Info.Codec);
        Assert.False(source.Info.IsHardwareAccelerated);
        Assert.InRange(source.Info.Duration.TotalSeconds, 2.4, 2.6);
        Assert.Equal((double)SyntheticVideoWriter.Width / SyntheticVideoWriter.Height, source.Info.DisplayAspectRatio, precision: 3);
    }

    [Fact]
    public void Avi_ReadsPictureLikeMp4()
    {
        var path = _fixture.Combine("stari spot.avi");
        AviTestWriter.Write(path);

        using var source = MediaFoundationVideoSource.TryOpen(path, Software);

        Assert.NotNull(source);
        Assert.Equal(AviTestWriter.Width, source.Info.Width);
        Assert.Equal(AviTestWriter.Height, source.Info.Height);
        Assert.Equal(AviTestWriter.FramesPerSecond, source.Info.FrameRate, precision: 2);

        var pool = new VideoFramePool();
        var index = 0;
        while (source.ReadFrame(TimeSpan.Zero, pool) is { Status: VideoReadStatus.Frame, Frame: { } frame })
        {
            Assert.Equal(index, SyntheticVideoWriter.GetIndex(SyntheticVideoWriter.AverageLevel(frame)));
            pool.Return(frame);
            index++;
        }

        Assert.Equal(AviTestWriter.FramesPerSecond, index);
    }

    [Fact]
    public void ReadFrame_GivesEveryFrameInOrder_WithTimestampsAndContent()
    {
        using var source = MediaFoundationVideoSource.TryOpen(_fixture.VideoPath, Software)!;
        var pool = new VideoFramePool();

        var index = 0;
        while (true)
        {
            var result = source.ReadFrame(TimeSpan.Zero, pool);
            if (result.Status == VideoReadStatus.EndOfStream)
            {
                break;
            }

            Assert.Equal(VideoReadStatus.Frame, result.Status);
            var frame = result.Frame!;
            Assert.Equal(SyntheticVideoWriter.Width, frame.Width);
            Assert.Equal(SyntheticVideoWriter.Height, frame.Height);
            AssertNear(SyntheticVideoFixture.FrameDuration * index, frame.Timestamp);
            AssertNear(SyntheticVideoFixture.FrameDuration, frame.Duration);
            Assert.Equal(index, SyntheticVideoWriter.GetIndex(SyntheticVideoWriter.AverageLevel(frame)));
            pool.Return(frame);
            index++;
        }

        Assert.Equal(SyntheticVideoFixture.FrameCount, index);
    }

    [Fact]
    public void Seek_ThenReadWithDiscard_GivesFrameAtPosition_WithoutCopyingEarlierOnes()
    {
        using var source = MediaFoundationVideoSource.TryOpen(_fixture.VideoPath, Software)!;
        var pool = new VideoFramePool();
        var target = TimeSpan.FromSeconds(1.55);

        source.Seek(target);
        VideoReadResult result;
        do
        {
            result = source.ReadFrame(target, pool);
            if (result.Status == VideoReadStatus.Skipped)
            {
                Assert.True(result.End <= target);
            }
        }
        while (result.Status == VideoReadStatus.Skipped);

        Assert.Equal(VideoReadStatus.Frame, result.Status);
        AssertNear(TimeSpan.FromSeconds(1.5), result.Frame!.Timestamp);
        Assert.Equal(15, SyntheticVideoWriter.GetIndex(SyntheticVideoWriter.AverageLevel(result.Frame)));
    }

    [Fact]
    public void Seek_Backward_StartsAgainFromEarlierFrame()
    {
        using var source = MediaFoundationVideoSource.TryOpen(_fixture.VideoPath, Software)!;
        var pool = new VideoFramePool();
        for (var index = 0; index < 20; index++)
        {
            source.ReadFrame(TimeSpan.Zero, pool);
        }

        source.Seek(TimeSpan.Zero);
        var result = source.ReadFrame(TimeSpan.Zero, pool);

        Assert.Equal(VideoReadStatus.Frame, result.Status);
        Assert.Equal(TimeSpan.Zero, result.Frame!.Timestamp);
        Assert.Equal(0, SyntheticVideoWriter.GetIndex(SyntheticVideoWriter.AverageLevel(result.Frame)));
    }

    [Fact]
    public void TryOpen_FileWithoutVideo_ReturnsNull() =>
        Assert.Null(MediaFoundationVideoSource.TryOpen(_fixture.AudioOnlyPath, Software));

    [Fact]
    public void TryOpen_MissingFile_ThrowsNotFound()
    {
        var exception = Assert.Throws<VideoOpenException>(
            () => MediaFoundationVideoSource.TryOpen(_fixture.Combine("nema.mp4"), Software));

        Assert.Equal(MediaOpenError.NotFound, exception.Error);
    }

    [Fact]
    public void TryOpen_NotAMediaFile_ThrowsUnsupported()
    {
        var path = _fixture.Combine("smeće.mp4");
        Audio.AudioTestFiles.WriteGarbage(path, 4096);

        var exception = Assert.Throws<VideoOpenException>(() => MediaFoundationVideoSource.TryOpen(path, Software));

        Assert.NotEqual(MediaOpenError.NotFound, exception.Error);
    }

    // Grafička karta (ili njen nedostatak, npr. na serveru) ne sme da promeni rezultat: bez nje slika ide softverski.
    [Fact]
    public void TryOpen_WithHardwareDecoding_DecodesSameFrames()
    {
        using var source = MediaFoundationVideoSource.TryOpen(_fixture.VideoPath, VideoSourceOptions.Default)!;
        var pool = new VideoFramePool();

        for (var index = 0; index < 5; index++)
        {
            var result = source.ReadFrame(TimeSpan.Zero, pool);
            Assert.Equal(VideoReadStatus.Frame, result.Status);
            Assert.Equal(SyntheticVideoWriter.Width, result.Frame!.Width);
            Assert.Equal(index, SyntheticVideoWriter.GetIndex(SyntheticVideoWriter.AverageLevel(result.Frame)));
        }
    }

    [Fact]
    public void Factory_OpensThroughMediaFoundation()
    {
        var factory = new MediaFoundationVideoSourceFactory();

        using var source = factory.TryOpen(_fixture.VideoPath, Software);

        Assert.NotNull(source);
        Assert.Null(factory.TryOpen(_fixture.AudioOnlyPath, Software));
    }

    private static void AssertNear(TimeSpan expected, TimeSpan actual) =>
        Assert.InRange(actual, expected - TimeSpan.FromMilliseconds(2), expected + TimeSpan.FromMilliseconds(2));
}
