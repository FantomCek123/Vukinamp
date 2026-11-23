namespace VukinamP.UI.MediaControls;

public sealed class MediaControlButtonEventArgs(MediaControlButton button) : EventArgs
{
    public MediaControlButton Button { get; } = button;
}
