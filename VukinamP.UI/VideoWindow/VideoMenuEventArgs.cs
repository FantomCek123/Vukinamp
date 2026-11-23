namespace VukinamP.UI.VideoWindow;

/// <summary>Meni prozora "Video" treba otvoriti na tački ekrana (desni klik, dugme menija, Shift+F10).</summary>
public sealed class VideoMenuEventArgs(Point screenLocation) : EventArgs
{
    public Point ScreenLocation { get; } = screenLocation;
}
