namespace VukinamP.Ffmpeg;

/// <summary>FFmpeg nije dostupan: nije mogao da se preuzme ili da se pokrene.</summary>
public sealed class FfmpegUnavailableException : Exception
{
    public FfmpegUnavailableException()
        : this("FFmpeg nije dostupan.")
    {
    }

    public FfmpegUnavailableException(string message)
        : base(message)
    {
    }

    public FfmpegUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
