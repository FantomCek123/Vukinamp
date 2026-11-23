using VukinamP.Core.Playlists;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>Meni kartice plejliste: koja je plejlista i gde na ekranu.</summary>
public sealed class PlaylistTabMenuEventArgs(PlaylistId playlistId, Point screenPoint) : EventArgs
{
    public PlaylistId PlaylistId { get; } = playlistId;

    public Point ScreenPoint { get; } = screenPoint;
}
