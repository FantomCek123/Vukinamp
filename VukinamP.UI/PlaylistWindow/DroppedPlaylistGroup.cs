namespace VukinamP.UI.PlaylistWindow;

/// <summary>Nova plejlista od prevučenog: ime i putanje (folder, ili fajlovi i linkovi) iz kojih se uvoze pesme.</summary>
public sealed record DroppedPlaylistGroup(string Name, IReadOnlyList<string> Sources);
