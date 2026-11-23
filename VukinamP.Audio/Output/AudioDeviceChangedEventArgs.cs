namespace VukinamP.Audio.Output;

/// <summary>Promena audio uređaja.</summary>
public sealed class AudioDeviceChangedEventArgs : EventArgs
{
    public AudioDeviceChangedEventArgs(AudioDeviceChangeKind kind)
    {
        Kind = kind;
    }

    public AudioDeviceChangeKind Kind { get; }
}
