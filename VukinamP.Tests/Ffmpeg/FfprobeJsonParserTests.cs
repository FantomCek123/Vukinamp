using VukinamP.Ffmpeg.Probing;

namespace VukinamP.Tests.Ffmpeg;

/// <summary>Čitanje izlaza FFprobe-a i izbor zapisa koji se pušta (MKV serija: HEVC, E-AC3, titlovi, omot).</summary>
public sealed class FfprobeJsonParserTests
{
    private const string SeriesEpisode = """
        {
          "streams": [
            { "index": 0, "codec_name": "hevc", "codec_type": "video", "width": 1920, "height": 1080,
              "sample_aspect_ratio": "1:1", "r_frame_rate": "24000/1001", "avg_frame_rate": "24000/1001",
              "disposition": { "default": 1, "attached_pic": 0 } },
            { "index": 1, "codec_name": "eac3", "codec_type": "audio", "sample_rate": "48000", "channels": 6,
              "channel_layout": "5.1(side)", "disposition": { "default": 0 }, "tags": { "language": "ger" } },
            { "index": 2, "codec_name": "eac3", "codec_type": "audio", "sample_rate": "48000", "channels": 6,
              "disposition": { "default": 1 }, "tags": { "language": "eng" } },
            { "index": 3, "codec_name": "subrip", "codec_type": "subtitle", "tags": { "language": "srp" } },
            { "index": 4, "codec_name": "mjpeg", "codec_type": "video", "width": 600, "height": 600,
              "disposition": { "default": 0, "attached_pic": 1 } }
          ],
          "format": { "filename": "S01E01.mkv", "duration": "3326.432000", "format_name": "matroska,webm" }
        }
        """;

    [Fact]
    public void Parse_SeriesEpisode_ReadsDurationAndTracks()
    {
        var probe = FfprobeJsonParser.Parse(SeriesEpisode);

        Assert.Equal(3326.432, probe.Duration.TotalSeconds, 3);
        Assert.Equal(5, probe.Streams.Count);

        var video = probe.Streams[0];
        Assert.Equal(ProbedTrackKind.Video, video.Kind);
        Assert.Equal("hevc", video.CodecName);
        Assert.Equal(1920, video.Width);
        Assert.Equal(1080, video.Height);
        Assert.Equal(24000.0 / 1001, video.FrameRate, 6);
        Assert.Equal(1, video.SampleAspectRatio);

        var audio = probe.Streams[1];
        Assert.Equal(ProbedTrackKind.Audio, audio.Kind);
        Assert.Equal(48000, audio.SampleRate);
        Assert.Equal(6, audio.Channels);
        Assert.Equal("ger", audio.Language);
        Assert.False(audio.IsDefault);

        Assert.Equal(ProbedTrackKind.Subtitle, probe.Streams[3].Kind);
        Assert.True(probe.Streams[4].IsAttachedPicture);
    }

    [Fact]
    public void GetTracks_PreferDefault_AndSkipCoverArt()
    {
        var probe = FfprobeJsonParser.Parse(SeriesEpisode);

        Assert.Equal(2, probe.GetAudioTrack()?.Index);
        Assert.Equal(0, probe.GetVideoTrack()?.Index);
    }

    [Fact]
    public void GetTracks_WithoutDefault_TakeFirst_AndCoverIsNotVideo()
    {
        var probe = FfprobeJsonParser.Parse("""
            { "streams": [
                { "index": 0, "codec_type": "video", "codec_name": "png", "width": 500, "height": 500,
                  "disposition": { "attached_pic": 1 } },
                { "index": 1, "codec_type": "audio", "codec_name": "opus", "sample_rate": 48000, "channels": 2 },
                { "index": 2, "codec_type": "audio", "codec_name": "vorbis", "sample_rate": 44100, "channels": 2 } ] }
            """);

        Assert.Equal(1, probe.GetAudioTrack()?.Index);
        Assert.Null(probe.GetVideoTrack());
        Assert.Equal(TimeSpan.Zero, probe.Duration);
    }

    [Fact]
    public void Parse_DurationMissingInFormat_UsesLongestTrack()
    {
        var probe = FfprobeJsonParser.Parse("""
            { "streams": [
                { "index": 0, "codec_type": "audio", "duration": "12.5" },
                { "index": 1, "codec_type": "video", "duration": 13.25 } ],
              "format": { "duration": "N/A" } }
            """);

        Assert.Equal(13.25, probe.Duration.TotalSeconds, 3);
    }

    [Fact]
    public void Parse_OddValues_AreZeroOrSkipped()
    {
        var probe = FfprobeJsonParser.Parse("""
            { "streams": [
                { "codec_type": "audio" },
                { "index": -1, "codec_type": "audio" },
                { "index": 3, "codec_type": "data", "sample_rate": "abc", "channels": "x", "avg_frame_rate": "0/0",
                  "sample_aspect_ratio": "0:1" },
                "not an object" ] }
            """);

        var stream = Assert.Single(probe.Streams);
        Assert.Equal(ProbedTrackKind.Other, stream.Kind);
        Assert.Equal(0, stream.SampleRate);
        Assert.Equal(0, stream.Channels);
        Assert.Equal(0, stream.FrameRate);
        Assert.Equal(1, stream.SampleAspectRatio);
        Assert.Null(probe.GetAudioTrack());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1, 2]")]
    [InlineData("")]
    public void Parse_NotAnObject_Throws(string json)
    {
        Assert.Throws<FormatException>(() => FfprobeJsonParser.Parse(json));
    }

    [Theory]
    [InlineData("25/1", 25)]
    [InlineData("30000/1001", 29.97003)]
    [InlineData("0/0", 0)]
    [InlineData("5/0", 0)]
    [InlineData("12.5", 12.5)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    [InlineData("a/b", 0)]
    public void ParseRatio_ReadsFractions(string? text, double expected)
    {
        Assert.Equal(expected, FfprobeJsonParser.ParseRatio(text), 4);
    }

    [Fact]
    public void ParseRatio_AspectSeparator()
    {
        Assert.Equal(16.0 / 15, FfprobeJsonParser.ParseRatio("16:15", ':'), 6);
    }
}
