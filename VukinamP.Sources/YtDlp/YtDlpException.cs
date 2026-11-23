namespace VukinamP.Sources.YtDlp;

/// <summary>yt-dlp nije uspeo; <see cref="Kind"/> kaže da li je pesma trajno nedostupna, problem prolazan ili treba poruka korisniku.</summary>
public class YtDlpException : Exception
{
    public YtDlpException()
        : this("yt-dlp nije uspeo.")
    {
    }

    public YtDlpException(string message)
        : this(YtDlpErrorKind.Unknown, message)
    {
    }

    public YtDlpException(string message, Exception innerException)
        : this(YtDlpErrorKind.Unknown, message, innerException)
    {
    }

    public YtDlpException(YtDlpErrorKind kind, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
    }

    public YtDlpErrorKind Kind { get; }
}
