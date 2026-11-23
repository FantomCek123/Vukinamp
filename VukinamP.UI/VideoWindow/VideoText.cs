using System.Globalization;
using VukinamP.Video.Decoding;
using VukinamP.Video.Settings;

namespace VukinamP.UI.VideoWindow;

/// <summary>Tekstovi prozora "Video": opis snimka u donjoj traci i natpisi na slici.</summary>
public static class VideoText
{
    public const string SnapshotFailed = "Snapshot failed";
    public const string NoPicture = "No picture to save";
    public const string AlwaysOnTopOn = "Always on top: on";
    public const string AlwaysOnTopOff = "Always on top: off";
    public const string SubtitlesOn = "Subtitles: on";
    public const string SubtitlesOff = "Subtitles: off";
    public const string NoSubtitles = "No subtitles for this video";
    public const string NoVideo = "No video is playing";
    public const string SubtitlesFailed = "The subtitles could not be read";
    public const string LoadSubtitlesTitle = "Load subtitles";

    private const string SubtitlesPrefix = "Subtitles: ";

    private const string Separator = ", ";
    private const string AspectPrefix = "Aspect ratio: ";
    private const string VolumePrefix = "Volume: ";
    private const string PercentSuffix = "%";
    private const double Percent = 100;
    private const string SnapshotPrefix = "Snapshot saved: ";
    private const string PixelsSeparator = "×";
    private const string FramesPerSecond = " fps";

    /// <summary>"H.264, 1920×1080, 25 fps" (broj slika samo kad je poznat).</summary>
    public static string FormatInfo(VideoStreamInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);

        var text = string.Create(CultureInfo.InvariantCulture, $"{info.Codec}{Separator}{info.Width}{PixelsSeparator}{info.Height}");
        return info.FrameRate > 0
            ? text + Separator + info.FrameRate.ToString("0.##", CultureInfo.InvariantCulture) + FramesPerSecond
            : text;
    }

    public static string FormatAspectRatio(VideoAspectRatio mode) => AspectPrefix + GetAspectRatioName(mode);

    /// <summary>"Volume: 55%" (glasnoća 0–1).</summary>
    public static string FormatVolume(float volume) =>
        VolumePrefix + Math.Round(volume * Percent).ToString(CultureInfo.InvariantCulture) + PercentSuffix;

    public static string GetAspectRatioName(VideoAspectRatio mode) => mode switch
    {
        VideoAspectRatio.Wide => "16:9",
        VideoAspectRatio.Standard => "4:3",
        VideoAspectRatio.Stretch => "Stretch",
        _ => "Auto",
    };

    public static string FormatSnapshotSaved(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return SnapshotPrefix + Path.GetFileName(path);
    }

    /// <summary>"Subtitles: film.srt" (učitani titlovi).</summary>
    public static string FormatSubtitlesLoaded(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return SubtitlesPrefix + Path.GetFileName(path);
    }
}
