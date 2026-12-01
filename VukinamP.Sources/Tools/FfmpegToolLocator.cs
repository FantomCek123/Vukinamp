using VukinamP.Ffmpeg;

namespace VukinamP.Sources.Tools;

/// <summary>
/// FFmpeg i FFprobe iz foldera alata (<see cref="ExternalTools.Ffmpeg"/>): prvi put se preuzimaju i proveravaju kao i
/// ostali alati, posle se samo proverava da se pokreću (jednom po pokretanju programa).
/// </summary>
public sealed class FfmpegToolLocator : IFfmpegLocator
{
    private readonly ExternalToolManager _tools;

    public FfmpegToolLocator(ExternalToolManager tools)
    {
        ArgumentNullException.ThrowIfNull(tools);
        _tools = tools;
    }

    public async Task<FfmpegTools> GetToolsAsync(CancellationToken cancellationToken = default)
    {
        string ffmpegPath;
        try
        {
            ffmpegPath = await _tools.EnsureInstalledAsync(ExternalTools.Ffmpeg, cancellationToken).ConfigureAwait(false);
        }
        catch (ToolInstallException exception)
        {
            throw new FfmpegUnavailableException(exception.Message, exception);
        }
        catch (ObjectDisposedException exception)
        {
            // Program se gasi.
            throw new FfmpegUnavailableException("FFmpeg nije dostupan: program se gasi.", exception);
        }

        var ffprobePath = Path.Combine(Path.GetDirectoryName(ffmpegPath)!, ExternalTools.FfprobeFileName);
        if (!File.Exists(ffprobePath))
        {
            // Neko je obrisao samo FFprobe: bez programa sledeća priprema preuzima ceo folder ponovo.
            try
            {
                File.Delete(ffmpegPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // FFmpeg je upravo pokrenut; pokušava se sledeći put.
            }

            _tools.Invalidate(ExternalTools.Ffmpeg);
            throw new FfmpegUnavailableException($"Pored FFmpeg-a nema programa {ExternalTools.FfprobeFileName}.");
        }

        return new FfmpegTools(ffmpegPath, ffprobePath);
    }
}
