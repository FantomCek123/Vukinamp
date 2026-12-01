using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Core.Media;
using VukinamP.Ffmpeg;

namespace VukinamP.Video.Decoding;

/// <summary>
/// Slika preko Media Foundation-a (<see cref="IVideoSourceFactory"/> koji se daje, hardversko dekodovanje Windowsa), a
/// kad on ne zna format ili kodek, preko FFmpeg-a (<see cref="FfmpegVideoSource"/>).
/// </summary>
public sealed partial class FallbackVideoSourceFactory : IVideoSourceFactory
{
    private readonly IVideoSourceFactory _primary;
    private readonly FfmpegMedia _ffmpeg;
    private readonly ILogger _logger;

    public FallbackVideoSourceFactory(IVideoSourceFactory primary, FfmpegMedia ffmpeg, ILogger<FallbackVideoSourceFactory>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(primary);
        ArgumentNullException.ThrowIfNull(ffmpeg);

        _primary = primary;
        _ffmpeg = ffmpeg;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    public IVideoFrameSource? TryOpen(string path, VideoSourceOptions options)
    {
        try
        {
            return _primary.TryOpen(path, options);
        }
        catch (VideoOpenException exception) when (exception.Error == MediaOpenError.UnsupportedFormat)
        {
            var source = FfmpegVideoSource.TryOpen(path, options, _ffmpeg);
            if (source is not null)
            {
                LogUsingFfmpeg(_logger, path, source.Info.Codec);
            }

            return source;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sliku fajla '{Path}' Windows ne ume da dekoduje, pa ide preko FFmpeg-a ({Codec}).")]
    private static partial void LogUsingFfmpeg(ILogger logger, string path, string codec);
}
