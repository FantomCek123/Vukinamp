using VukinamP.Video.Decoding;
using VukinamP.Video.Playback;

namespace VukinamP.Tests.Video;

/// <summary>
/// Ceo put slike na sintetičkom videu (svaka slika nosi svoj redni broj u svetlini): pozicija zvuka, kašnjenje izlaza i
/// kašnjenje zvuka daju vreme slike, a dekoder za to vreme prikazuje baš onu sliku koja tada počinje.
/// </summary>
public sealed class VideoSyncTests : IClassFixture<SyntheticVideoFixture>
{
    private static readonly TimeSpan OutputLatency = TimeSpan.FromMilliseconds(105);
    private static readonly VideoSourceOptions Software = new() { UseHardwareDecoding = false };

    private readonly SyntheticVideoFixture _fixture;

    public VideoSyncTests(SyntheticVideoFixture fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData(500, 0, 3)]       // 0,395 s → slika 3 (0,3–0,4 s)
    [InlineData(1000, 0, 8)]      // 0,895 s
    [InlineData(1000, 250, 11)]   // zvuk kasni 250 ms: slika ide napred, 1,145 s
    [InlineData(1000, -300, 5)]   // zvuk ranije (Bluetooth): slika nazad, 0,595 s
    [InlineData(2000, 50, 19)]    // 1,945 s
    public void ShownFrame_MatchesAudioPositionAndDelay(int audioMilliseconds, int delayMilliseconds, int expectedIndex)
    {
        using var decoder = new VideoDecoder(MediaFoundationVideoSource.TryOpen(_fixture.VideoPath, Software)!);
        var time = VideoTimeline.GetVideoTime(
            TimeSpan.FromMilliseconds(audioMilliseconds),
            OutputLatency,
            TimeSpan.FromMilliseconds(delayMilliseconds));

        var frame = VideoDecoderTests.WaitForFrame(decoder, time, frame => frame.Timestamp <= time && frame.End > time);

        Assert.Equal(expectedIndex, SyntheticVideoWriter.GetIndex(SyntheticVideoWriter.AverageLevel(frame)));
        Assert.True(frame.Timestamp <= time);
    }

    [Fact]
    public void PlaybackForward_ThenSeekBack_ThenDelayChange_PictureFollowsSound()
    {
        using var decoder = new VideoDecoder(MediaFoundationVideoSource.TryOpen(_fixture.VideoPath, Software)!);
        var delay = TimeSpan.Zero;

        // Zvuk svira od 0,2 do 1,6 s u koracima od 50 ms (kao otkucaji prikaza): slika uvek odgovara zvuku.
        for (var audio = TimeSpan.FromMilliseconds(200); audio <= TimeSpan.FromMilliseconds(1600); audio += TimeSpan.FromMilliseconds(50))
        {
            AssertShows(decoder, audio, delay);
        }

        // Premotavanje zvuka unazad, pa kašnjenje zvuka +200 ms.
        AssertShows(decoder, TimeSpan.FromMilliseconds(400), delay);
        delay = TimeSpan.FromMilliseconds(200);
        AssertShows(decoder, TimeSpan.FromMilliseconds(400), delay);
        AssertShows(decoder, TimeSpan.FromMilliseconds(900), delay);

        Assert.Equal(1, decoder.SeekCount);
        Assert.Null(decoder.Error);
    }

    private static void AssertShows(VideoDecoder decoder, TimeSpan audio, TimeSpan delay)
    {
        var time = VideoTimeline.GetVideoTime(audio, OutputLatency, delay);
        var expected = (int)(time.Ticks / SyntheticVideoFixture.FrameDuration.Ticks);

        var frame = VideoDecoderTests.WaitForFrame(decoder, time, frame => frame.Timestamp <= time && frame.End > time);

        Assert.Equal(expected, SyntheticVideoWriter.GetIndex(SyntheticVideoWriter.AverageLevel(frame)));
    }
}
