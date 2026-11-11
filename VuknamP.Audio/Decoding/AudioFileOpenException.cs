namespace VuknamP.Audio.Decoding;

/// <summary>Audio fajl nije mogao da se otvori za dekodovanje.</summary>
public sealed class AudioFileOpenException : Exception
{
    public AudioFileOpenException()
        : this(string.Empty, AudioOpenError.Unreadable)
    {
    }

    public AudioFileOpenException(string message)
        : base(message)
    {
        FilePath = string.Empty;
        Error = AudioOpenError.Unreadable;
    }

    public AudioFileOpenException(string message, Exception innerException)
        : base(message, innerException)
    {
        FilePath = string.Empty;
        Error = AudioOpenError.Unreadable;
    }

    public AudioFileOpenException(string filePath, AudioOpenError error, Exception? innerException = null)
        : base(CreateMessage(filePath, error), innerException)
    {
        FilePath = filePath;
        Error = error;
    }

    /// <summary>Putanja fajla koji nije otvoren.</summary>
    public string FilePath { get; }

    public AudioOpenError Error { get; }

    private static string CreateMessage(string filePath, AudioOpenError error) => error switch
    {
        AudioOpenError.FileNotFound => $"Fajl '{filePath}' ne postoji.",
        AudioOpenError.UnsupportedFormat => $"Format fajla '{filePath}' nije podržan ili fajl nema audio zapis.",
        _ => $"Fajl '{filePath}' ne može da se pročita.",
    };
}
