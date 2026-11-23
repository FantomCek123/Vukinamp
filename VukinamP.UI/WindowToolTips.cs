using VukinamP.UI.MainWindow;
using VukinamP.UI.PlaylistWindow;
using VukinamP.UI.Shortcuts;
using VukinamP.UI.VideoWindow;

namespace VukinamP.UI;

/// <summary>Kratki opisi dugmadi i kontrola za oba prozora, sa prečicom iz <see cref="ShortcutCatalog"/> kad je ima.</summary>
public static class WindowToolTips
{
    public const string NewPlaylist = "New playlist";

    public static string Get(MainWindowPart part) => part switch
    {
        MainWindowPart.MenuButton => "Main menu",
        MainWindowPart.MinimizeButton => "Minimize",
        MainWindowPart.CloseButton => "Close",
        MainWindowPart.Time => "Click to switch between elapsed and remaining time",
        MainWindowPart.Transition => With("Transition: playlist weights and time; click for transition properties", ShortcutAction.ShowTransition),
        MainWindowPart.Volume => WithKeys("Volume (mouse wheel)", "Up / Down"),
        MainWindowPart.Balance => "Balance (left / right speaker)",
        MainWindowPart.PositionBar => WithKeys("Seek: click or drag", "Left / Right"),
        MainWindowPart.Previous => With("Previous track", ShortcutAction.Previous),
        MainWindowPart.Play => With("Play", ShortcutAction.Play),
        MainWindowPart.Pause => With("Pause / resume", ShortcutAction.Pause),
        MainWindowPart.Stop => With("Stop", ShortcutAction.Stop),
        MainWindowPart.Next => With("Next track", ShortcutAction.Next),
        MainWindowPart.Eject => With("Add files or folder (Search)", ShortcutAction.ShowSearch),
        MainWindowPart.Shuffle => "Shuffle: play tracks in random order",
        MainWindowPart.Repeat => "Repeat: start over when all tracks have played",
        MainWindowPart.Playlist => With("Show / hide playlist editor", ShortcutAction.TogglePlaylistEditor),
        MainWindowPart.Visualization => "Visualization: click to switch between spectrum analyzer, oscilloscope and off",
        _ => string.Empty,
    };

    public static string Get(PlaylistWindowPart part) => part switch
    {
        PlaylistWindowPart.CloseButton => With("Close playlist editor", ShortcutAction.TogglePlaylistEditor),
        PlaylistWindowPart.AddButton => With("Add files or folder (Search)", ShortcutAction.ShowSearch),
        PlaylistWindowPart.RemoveButton => WithKeys("Remove selected tracks", "Del"),
        PlaylistWindowPart.EnqueueButton => With("Add selected tracks to queue", ShortcutAction.Enqueue),
        PlaylistWindowPart.ListMenuButton => "Playlist menu: new, rename, remove, load, save…",
        PlaylistWindowPart.HideQueueButton => "Hide the queue (\"Show queue\" in the playlist menu brings it back; right-click the queue to clear it)",
        PlaylistWindowPart.SortButton => "Sort playlist: title, artist, file name, path, length, reverse, random, original order (as added)",
        _ => string.Empty,
    };

    public static string Get(VideoWindowPart part) => part switch
    {
        VideoWindowPart.CloseButton => With("Close the Video window", ShortcutAction.ToggleVideoWindow),
        VideoWindowPart.MinimizeButton => "Minimize (the window stays on the taskbar; Alt+V brings it back)",
        VideoWindowPart.FullscreenButton => With("Full screen (or double-click the picture)", ShortcutAction.ToggleFullscreen),
        VideoWindowPart.MenuButton => "Video menu (or right-click)",
        _ => string.Empty,
    };

    private static string With(string text, ShortcutAction action) => WithKeys(text, ShortcutCatalog.GetKeyText(action));

    private static string WithKeys(string text, string keys) => keys.Length == 0 ? text : text + " (" + keys + ")";
}
