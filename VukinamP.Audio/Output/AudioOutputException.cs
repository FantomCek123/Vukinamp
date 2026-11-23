namespace VukinamP.Audio.Output;

/// <summary>Audio izlaz nije mogao da se otvori (nema uređaja, uređaj zauzet ili ne prihvata format).</summary>
public sealed class AudioOutputException : Exception
{
    public AudioOutputException()
        : this("Audio izlaz nije mogao da se otvori.")
    {
    }

    public AudioOutputException(string message)
        : base(message)
    {
    }

    public AudioOutputException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
