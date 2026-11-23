using VukinamP.Audio.Conversion;

namespace VukinamP.Tests.Audio;

public sealed class StereoChannelMixerTests
{
    private const int SampleRate = 48_000;
    private const float Tolerance = 1e-6f;

    // 5.1 po Windows redosledu.
    private const int FrontLeft = 0;
    private const int FrontRight = 1;
    private const int Center = 2;
    private const int LowFrequency = 3;
    private const int SurroundLeft = 4;
    private const int SurroundRight = 5;
    private const int Surround51Channels = 6;

    [Fact]
    public void Read_Mono_CopiesToBothChannelsAtFullLevel()
    {
        var mixer = new StereoChannelMixer(new ArraySampleProvider([0.5f, -0.25f, 1f], SampleRate, 1));

        var output = ArraySampleProvider.ReadAll(mixer, 64);

        Assert.Equal([0.5f, 0.5f, -0.25f, -0.25f, 1f, 1f], output);
        Assert.Equal(2, mixer.WaveFormat.Channels);
        Assert.Equal(SampleRate, mixer.WaveFormat.SampleRate);
    }

    [Fact]
    public void Read_Stereo_PassesThrough()
    {
        var input = new[] { 0.1f, 0.2f, 0.3f, 0.4f };
        var mixer = new StereoChannelMixer(new ArraySampleProvider(input, SampleRate, 2));

        Assert.Equal(input, ArraySampleProvider.ReadAll(mixer, 64));
    }

    [Fact]
    public void Read_Surround51_FrontLeftGoesOnlyLeft()
    {
        var (left, right) = MixSingleChannel(Surround51Channels, FrontLeft);

        Assert.True(left > 0);
        Assert.Equal(0f, right);
    }

    [Fact]
    public void Read_Surround51_FrontRightGoesOnlyRight()
    {
        var (left, right) = MixSingleChannel(Surround51Channels, FrontRight);

        Assert.Equal(0f, left);
        Assert.True(right > 0);
    }

    [Fact]
    public void Read_Surround51_CenterGoesEquallyToBothAndQuieterThanFront()
    {
        var (frontLeft, _) = MixSingleChannel(Surround51Channels, FrontLeft);
        var (left, right) = MixSingleChannel(Surround51Channels, Center);

        Assert.Equal(left, right, Tolerance);
        Assert.True(left < frontLeft);
    }

    [Fact]
    public void Read_Surround51_LowFrequencyChannelIsDropped()
    {
        var (left, right) = MixSingleChannel(Surround51Channels, LowFrequency);

        Assert.Equal(0f, left);
        Assert.Equal(0f, right);
    }

    [Fact]
    public void Read_Surround51_SurroundsGoToTheirSide()
    {
        var (leftOfLeft, rightOfLeft) = MixSingleChannel(Surround51Channels, SurroundLeft);
        var (leftOfRight, rightOfRight) = MixSingleChannel(Surround51Channels, SurroundRight);

        Assert.True(leftOfLeft > 0);
        Assert.Equal(0f, rightOfLeft);
        Assert.Equal(0f, leftOfRight);
        Assert.True(rightOfRight > 0);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(10)]
    public void Read_AllChannelsAtFullScale_NeverExceedsFullScale(int channels)
    {
        var input = Enumerable.Repeat(1f, channels).ToArray();
        var mixer = new StereoChannelMixer(new ArraySampleProvider(input, SampleRate, channels));

        var output = ArraySampleProvider.ReadAll(mixer, 64);

        Assert.Equal(2, output.Length);
        Assert.InRange(output[0], 0f, 1f + Tolerance);
        Assert.InRange(output[1], 0f, 1f + Tolerance);
        Assert.Equal(output[0], output[1], Tolerance);
    }

    [Fact]
    public void Read_UnknownLayout_UsesOnlyFrontPair()
    {
        const int Channels = 10;

        var (leftOfFront, _) = MixSingleChannel(Channels, FrontLeft);
        var (leftOfOther, rightOfOther) = MixSingleChannel(Channels, Channels - 1);

        Assert.Equal(1f, leftOfFront);
        Assert.Equal(0f, leftOfOther);
        Assert.Equal(0f, rightOfOther);
    }

    [Fact]
    public void Read_ConvertsWholeFramesAndReturnsStereoSampleCount()
    {
        var input = Enumerable.Range(0, 6 * 5).Select(i => (float)i).ToArray();
        var mixer = new StereoChannelMixer(new ArraySampleProvider(input, SampleRate, Surround51Channels));

        var buffer = new float[7];
        var read = mixer.Read(buffer, 1, 6);

        Assert.Equal(6, read);
    }

    private static (float Left, float Right) MixSingleChannel(int channels, int activeChannel)
    {
        var input = new float[channels];
        input[activeChannel] = 1f;
        var mixer = new StereoChannelMixer(new ArraySampleProvider(input, SampleRate, channels));

        var output = ArraySampleProvider.ReadAll(mixer, 64);
        return (output[0], output[1]);
    }
}
