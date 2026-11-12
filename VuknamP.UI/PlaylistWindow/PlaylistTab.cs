using VuknamP.Core.Playlists;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>Kartica plejliste: Id i tekst (redni broj u tranziciji i ime).</summary>
public readonly record struct PlaylistTab(PlaylistId Id, string Text);
