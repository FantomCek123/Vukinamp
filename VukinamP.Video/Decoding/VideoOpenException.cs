using VukinamP.Core.Media;

namespace VukinamP.Video.Decoding;

/// <summary>Slika fajla ne može da se otvori; zvuk ide svojim putem i ne zavisi od ovoga.</summary>
public sealed class VideoOpenException : MediaOpenException
{
    public VideoOpenException()
        : this(string.Empty, MediaOpenError.Unreadable)
    {
    }

    public VideoOpenException(string message)
        : base(message, MediaOpenError.Unreadable)
    {
        FilePath = string.Empty;
    }

    public VideoOpenException(string message, Exception innerException)
        : base(message, MediaOpenError.Unreadable, innerException)
    {
        FilePath = string.Empty;
    }

    public VideoOpenException(string filePath, MediaOpenError error, Exception? innerException = null)
        : base(CreateMessage(filePath, error), error, innerException)
    {
        FilePath = filePath;
    }

    /// <summary>Putanja fajla čija slika nije otvorena.</summary>
    public string FilePath { get; }

    private static string CreateMessage(string filePath, MediaOpenError error) => error switch
    {
        MediaOpenError.NotFound => $"Fajl '{filePath}' ne postoji.",
        MediaOpenError.UnsupportedFormat => $"Slika fajla '{filePath}' nije u podržanom formatu (nema dekodera).",
        _ => $"Slika fajla '{filePath}' ne može da se pročita.",
    };
}
