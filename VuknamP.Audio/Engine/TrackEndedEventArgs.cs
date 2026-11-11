namespace VuknamP.Audio.Engine;

/// <summary>Trenutna pesma je odsvirana do kraja (ili je dekoder pukao, pa je odsvirano ono što je dekodovano).</summary>
public sealed class TrackEndedEventArgs : EventArgs
{
    public TrackEndedEventArgs(EngineTrack track, Exception? error)
    {
        ArgumentNullException.ThrowIfNull(track);

        Track = track;
        Error = error;
    }

    public EngineTrack Track { get; }

    /// <summary>Greška dekodera; <see langword="null"/> ako je pesma odsvirana do kraja bez greške.</summary>
    public Exception? Error { get; }
}
