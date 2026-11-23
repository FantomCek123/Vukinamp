using VukinamP.Core.Playlists;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>Kartica plejliste je prevučena: plejlista treba da bude na mestu <see cref="ToIndex"/> (redosled tranzicije).</summary>
public sealed class PlaylistMoveEventArgs(PlaylistId playlistId, int toIndex) : EventArgs
{
    public PlaylistId PlaylistId { get; } = playlistId;

    public int ToIndex { get; } = toIndex;
}
