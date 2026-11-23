namespace VukinamP.Sources.Subtitles;

/// <summary>Servis titlova nije dostupan, odbio je upit ili je vratio nešto što nije titl.</summary>
public sealed class SubtitleServiceException : Exception
{
    public SubtitleServiceException()
    {
    }

    public SubtitleServiceException(string message)
        : base(message)
    {
    }

    public SubtitleServiceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
