using VukinamP.Core.Tracks;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Izabrane pesme su prevučene u drugu listu (iz plejliste u queue ili obrnuto), ispred reda <see cref="TargetIndex"/>
/// te liste; −1 znači na kraj (ciljna lista ne dozvoljava mesto, npr. filtrirana plejlista).
/// </summary>
public sealed class TracksTransferEventArgs(IReadOnlyList<Track> tracks, int targetIndex) : EventArgs
{
    public IReadOnlyList<Track> Tracks { get; } = tracks;

    public int TargetIndex { get; } = targetIndex;
}
