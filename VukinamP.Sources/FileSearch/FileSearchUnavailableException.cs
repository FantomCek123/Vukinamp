namespace VukinamP.Sources.FileSearch;

/// <summary>Izvor pretrage trenutno ne radi (Everything je ugašen, ne odgovara ili odbija poruke).</summary>
public sealed class FileSearchUnavailableException : Exception
{
    public FileSearchUnavailableException()
    {
    }

    public FileSearchUnavailableException(string message)
        : base(message)
    {
    }

    public FileSearchUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
