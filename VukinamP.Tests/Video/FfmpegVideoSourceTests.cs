using VukinamP.Video.Decoding;

namespace VukinamP.Tests.Video;

/// <summary>Veličina slike koju FFmpeg šalje i nazivi kodeka iz FFprobe-a.</summary>
public sealed class FfmpegVideoSourceTests
{
    [Theory]
    [InlineData(1920, 1080, 1.0, 1920, 1080)]
    [InlineData(3840, 2160, 1.0, 1920, 1080)]
    [InlineData(1280, 720, 1.0, 1280, 720)]
    [InlineData(720, 576, 16.0 / 15, 768, 576)]
    [InlineData(720, 480, 32.0 / 27, 854, 480)]
    [InlineData(1440, 1080, 4.0 / 3, 1920, 1080)]
    [InlineData(4096, 1716, 1.0, 1920, 804)]
    [InlineData(321, 241, 1.0, 320, 240)]
    [InlineData(1, 1, 0.0, 2, 2)]
    public void GetOutputSize_SquarePixels_FitsFullHd_EvenDimensions(int width, int height, double aspect, int expectedWidth, int expectedHeight)
    {
        var (outputWidth, outputHeight) = FfmpegVideoSource.GetOutputSize(width, height, aspect);

        Assert.Equal(expectedWidth, outputWidth);
        Assert.Equal(expectedHeight, outputHeight);
    }

    [Theory]
    [InlineData("hevc", "HEVC")]
    [InlineData("h264", "H.264")]
    [InlineData("vp9", "VP9")]
    [InlineData("av1", "AV1")]
    [InlineData("mpeg2video", "MPEG-2")]
    [InlineData("vc1", "VC-1")]
    [InlineData("cinepak", "CINEPAK")]
    [InlineData("", "unknown")]
    public void FromFfmpegName_ReadableNames(string codecName, string expected)
    {
        Assert.Equal(expected, VideoCodecNames.FromFfmpegName(codecName));
    }
}
