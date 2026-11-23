namespace VukinamP.UI.PlaylistWindow;

/// <summary>Korisnik traži meni; <see cref="ScreenPoint"/> je mesto na ekranu.</summary>
public sealed class ContextMenuRequestedEventArgs(Point screenPoint) : EventArgs
{
    public Point ScreenPoint { get; } = screenPoint;
}
