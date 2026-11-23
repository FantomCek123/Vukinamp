namespace VukinamP.Audio.Output;

/// <summary>Stanje audio izlaza.</summary>
public enum AudioOutputState
{
    /// <summary>Nema izlaznog uređaja (ili nije mogao da se otvori); čeka se da se pojavi.</summary>
    NoDevice,

    /// <summary>Izlaz je otvoren, ali još nije pušten.</summary>
    Stopped,

    Playing,

    /// <summary>Izlaz je pauziran: zvuk ne teče i Windows može da uspava računar.</summary>
    Paused,
}
