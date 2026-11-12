using VuknamP.Core.Playlists;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>Fajlovi ili folderi prevučeni na karticu plejliste.</summary>
public sealed class PlaylistFilesDroppedEventArgs(PlaylistId playlistId, IReadOnlyList<string> paths) : EventArgs
{
    public PlaylistId PlaylistId { get; } = playlistId;

    public IReadOnlyList<string> Paths { get; } = paths;
}
