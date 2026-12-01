namespace VukinamP.Ffmpeg;

/// <summary>
/// Daje FFmpeg i FFprobe, a po potrebi ih prvo preuzima (sporo: desetine MB, samo prvi put). U programu je iza toga
/// menadžer spoljnih alata (Sources), u testovima lažni.
/// </summary>
public interface IFfmpegLocator
{
    /// <exception cref="FfmpegUnavailableException">FFmpeg nije mogao da se pripremi (npr. nema interneta).</exception>
    Task<FfmpegTools> GetToolsAsync(CancellationToken cancellationToken = default);
}
