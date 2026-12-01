using VukinamP.Ffmpeg;

namespace VukinamP.Tests.Ffmpeg;

/// <summary>Argumenti FFmpeg-a: premotavanje pre ulaza, izbor zapisa, sirov izlaz.</summary>
public sealed class FfmpegArgumentsTests
{
    private const string FilePath = @"C:\Serije\Euphoria (US) - S01E01 - Pilot (1080p x265).mkv";

    [Fact]
    public void DecodeAudio_FromStart_HasNoSeek_AndWritesFloatToPipe()
    {
        var arguments = FfmpegArguments.DecodeAudio(FilePath, streamIndex: 1, TimeSpan.Zero, channels: 6, sampleRate: 48000);

        Assert.DoesNotContain("-ss", arguments);
        AssertPair(arguments, "-i", FilePath);
        AssertPair(arguments, "-map", "0:1");
        AssertPair(arguments, "-ac", "6");
        AssertPair(arguments, "-ar", "48000");
        AssertPair(arguments, "-f", "f32le");
        AssertPair(arguments, "-v", "error");
        Assert.Contains("-nostdin", arguments);
        Assert.Equal("pipe:1", arguments[^1]);
    }

    [Fact]
    public void DecodeAudio_WithStart_SeeksBeforeInput()
    {
        var arguments = FfmpegArguments.DecodeAudio(FilePath, 2, TimeSpan.FromSeconds(83.25), 2, 44100).ToList();

        AssertPair(arguments, "-ss", "83.25");
        Assert.True(arguments.IndexOf("-ss") < arguments.IndexOf("-i"));
    }

    [Fact]
    public void DecodeVideo_ScalesToSize_WithConstantFrameRate_AndBgrx()
    {
        var arguments = FfmpegArguments.DecodeVideo(FilePath, 0, TimeSpan.FromMinutes(2), 1280, 720, 24000.0 / 1001, useHardwareDecoding: true).ToList();

        AssertPair(arguments, "-hwaccel", "auto");
        AssertPair(arguments, "-ss", "120");
        AssertPair(arguments, "-map", "0:0");
        AssertPair(arguments, "-vf", "scale=1280:720:flags=bicubic,setsar=1");
        AssertPair(arguments, "-fps_mode", "cfr");
        AssertPair(arguments, "-r", "23.976024");
        AssertPair(arguments, "-pix_fmt", "bgr0");
        AssertPair(arguments, "-f", "rawvideo");
        Assert.True(arguments.IndexOf("-hwaccel") < arguments.IndexOf("-i"));
    }

    [Fact]
    public void DecodeVideo_WithoutHardware_HasNoHwaccel()
    {
        var arguments = FfmpegArguments.DecodeVideo(FilePath, 0, TimeSpan.Zero, 640, 360, 25, useHardwareDecoding: false);

        Assert.DoesNotContain("-hwaccel", arguments);
        Assert.DoesNotContain("-ss", arguments);
    }

    [Fact]
    public void Probe_AsksForJsonFormatAndStreams()
    {
        var arguments = FfmpegArguments.Probe(FilePath);

        AssertPair(arguments, "-print_format", "json");
        Assert.Contains("-show_format", arguments);
        Assert.Contains("-show_streams", arguments);
        Assert.Equal(FilePath, arguments[^1]);
    }

    [Fact]
    public void Probe_HasNoFfmpegOnlyOptions()
    {
        // FFprobe odbija -nostdin ("Failed to set value '-v' for option 'nostdin'"), pa nijedan fajl ne bi bio prepoznat.
        Assert.DoesNotContain("-nostdin", FfmpegArguments.Probe(FilePath));
        Assert.Contains("-nostdin", FfmpegArguments.DecodeVideo(FilePath, 0, TimeSpan.Zero, 640, 360, 25, useHardwareDecoding: false));
    }

    private static void AssertPair(IReadOnlyList<string> arguments, string name, string value)
    {
        var list = arguments.ToList();
        var index = list.IndexOf(name);
        Assert.True(index >= 0 && index + 1 < list.Count, $"Nema argumenta {name}.");
        Assert.Equal(value, list[index + 1]);
    }
}
