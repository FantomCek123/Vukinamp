using VukinamP.Core.Media;

namespace VukinamP.Audio.Decoding;

/// <summary>Lokalni audio fajl nije mogao da se otvori za dekodovanje.</summary>
public sealed class AudioFileOpenException : MediaOpenException
{
    public AudioFileOpenException()
        : this(string.Empty, MediaOpenError.Unreadable)
    {
    }

    public AudioFileOpenException(string message)
        : base(message, MediaOpenError.Unreadable)
    {
        FilePath = string.Empty;
    }

    public AudioFileOpenException(string message, Exception innerException)
        : base(message, MediaOpenError.Unreadable, innerException)
    {
        FilePath = string.Empty;
    }

    public AudioFileOpenException(string filePath, MediaOpenError error, Exception? innerException = null)
        : base(CreateMessage(filePath, error), error, innerException)
    {
        FilePath = filePath;
    }

    /// <summary>Putanja fajla koji nije otvoren.</summary>
    public string FilePath { get; }

    private static string CreateMessage(string filePath, MediaOpenError error) => error switch
    {
        MediaOpenError.NotFound => $"Fajl '{filePath}' ne postoji.",
        MediaOpenError.UnsupportedFormat => $"Format fajla '{filePath}' nije podržan ili fajl nema audio zapis.",
        _ => $"Fajl '{filePath}' ne može da se pročita.",
    };
}
