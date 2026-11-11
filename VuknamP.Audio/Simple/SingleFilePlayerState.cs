namespace VuknamP.Audio.Simple;

/// <summary>Stanje <see cref="SingleFilePlayer"/>-a.</summary>
public enum SingleFilePlayerState
{
    /// <summary>Nijedan fajl nije otvoren.</summary>
    Empty,

    /// <summary>Fajl je otvoren, pozicija je na početku.</summary>
    Stopped,

    Playing,

    Paused,
}
