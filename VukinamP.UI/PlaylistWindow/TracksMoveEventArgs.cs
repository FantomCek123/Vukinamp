using VukinamP.Core.Tracks;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>Zahtev da se izabrane pesme premeste ispred pesme koja je na mestu <see cref="InsertIndex"/>.</summary>
public sealed class TracksMoveEventArgs(IReadOnlyList<TrackId> trackIds, int insertIndex) : EventArgs
{
    public IReadOnlyList<TrackId> TrackIds { get; } = trackIds;

    /// <summary>0 do broja pesama u listi; broj pesama znači na kraj.</summary>
    public int InsertIndex { get; } = insertIndex;
}
