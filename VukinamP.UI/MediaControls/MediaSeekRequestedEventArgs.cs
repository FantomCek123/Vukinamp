namespace VukinamP.UI.MediaControls;

public sealed class MediaSeekRequestedEventArgs(TimeSpan position) : EventArgs
{
    /// <summary>Tražena pozicija u pesmi.</summary>
    public TimeSpan Position { get; } = position;
}
