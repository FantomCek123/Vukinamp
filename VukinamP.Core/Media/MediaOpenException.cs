namespace VukinamP.Core.Media;

/// <summary>Pesma nije mogla da se otvori za puštanje (fajl, YouTube); kontroler je preskače.</summary>
public class MediaOpenException : Exception
{
    public MediaOpenException()
        : this("Pesma nije mogla da se otvori.")
    {
    }

    public MediaOpenException(string message)
        : this(message, MediaOpenError.Unreadable)
    {
    }

    public MediaOpenException(string message, Exception innerException)
        : this(message, MediaOpenError.Unreadable, innerException)
    {
    }

    public MediaOpenException(string message, MediaOpenError error, Exception? innerException = null)
        : base(message, innerException)
    {
        Error = error;
    }

    public MediaOpenError Error { get; }
}
