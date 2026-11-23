namespace VukinamP.Core.Engine;

/// <summary>Pesma koja je svirala je došla do kraja (ili je dekoder pukao, pa je odsvirano ono što je dekodovano).</summary>
public sealed class EngineTrackEndedEventArgs : EventArgs
{
    public EngineTrackEndedEventArgs(IEngineTrack track, Exception? error)
    {
        ArgumentNullException.ThrowIfNull(track);

        Track = track;
        Error = error;
    }

    public IEngineTrack Track { get; }

    /// <summary>Greška dekodera; <see langword="null"/> ako je pesma odsvirana do kraja.</summary>
    public Exception? Error { get; }
}
