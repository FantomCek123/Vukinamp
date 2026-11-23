namespace VukinamP.UI.PlaylistWindow;

/// <summary>Fajlovi ili folderi prevučeni u listu, sa mestom umetanja (0 do broja pesama; broj pesama je kraj).</summary>
public sealed class FilesDroppedEventArgs(IReadOnlyList<string> paths, int insertIndex) : EventArgs
{
    public IReadOnlyList<string> Paths { get; } = paths;

    public int InsertIndex { get; } = insertIndex;
}
