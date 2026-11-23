namespace VukinamP.Audio.Engine;

/// <summary>Stanje reprodukcije engine-a.</summary>
public enum AudioEngineState
{
    /// <summary>Nema trenutne pesme (posle Stop, na kraju pesme ili pre prve).</summary>
    Stopped,

    Playing,

    /// <summary>Trenutna pesma stoji na svojoj poziciji; izlaz je utišan i pauziran.</summary>
    Paused,
}
