namespace VuknamP.Audio.Simple;

/// <summary>Reprodukcija je stala sama: pesma je došla do kraja ili je izlaz javio grešku.</summary>
public sealed class PlaybackEndedEventArgs : EventArgs
{
    public PlaybackEndedEventArgs(Exception? error)
    {
        Error = error;
    }

    /// <summary>Greška izlaza ili dekodera; <see langword="null"/> ako je pesma odsvirana do kraja.</summary>
    public Exception? Error { get; }
}
