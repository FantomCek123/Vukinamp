using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace VukinamP.Video.Decoding;

/// <summary>Otvara sliku preko Media Foundation-a (<see cref="MediaFoundationVideoSource"/>).</summary>
public sealed class MediaFoundationVideoSourceFactory : IVideoSourceFactory
{
    private readonly ILogger _logger;

    public MediaFoundationVideoSourceFactory(ILogger<MediaFoundationVideoSource>? logger = null)
    {
        _logger = logger ?? NullLogger<MediaFoundationVideoSource>.Instance;
    }

    public IVideoFrameSource? TryOpen(string path, VideoSourceOptions options) =>
        MediaFoundationVideoSource.TryOpen(path, options, _logger);
}
