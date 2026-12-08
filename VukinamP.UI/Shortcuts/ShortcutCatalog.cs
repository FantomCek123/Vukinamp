namespace VukinamP.UI.Shortcuts;

/// <summary>
/// Sve prečice i radnje mišem na jednom mestu: prozori iz njega biraju radnju za taster, a dijalog "Keyboard
/// shortcuts" iz njega pravi spisak, pa spisak uvek odgovara stvarnom ponašanju. Tasteri su kao u Winampu.
/// </summary>
public static class ShortcutCatalog
{
    public static IReadOnlyList<ShortcutInfo> All { get; } =
    [
        new(Keys.B, "B", "Previous", "Plays the previous track from the history.", ShortcutScope.Everywhere, ShortcutAction.Previous),
        new(Keys.N, "N", "Next", "Plays the next track: queue first, then the playlists.", ShortcutScope.Everywhere, ShortcutAction.Next),
        new(Keys.X, "X", "Play", "Plays, or resumes a paused track.", ShortcutScope.Everywhere, ShortcutAction.Play),
        new(Keys.P, "P", "Pause", "Pauses the playing track; pressed again, resumes it.", ShortcutScope.Everywhere, ShortcutAction.Pause),
        new(Keys.Space, "Space", "Pause", "Pauses the playing track; pressed again, resumes it (the same as P; also in the Search window list).", ShortcutScope.Everywhere, ShortcutAction.Pause),
        new(Keys.V, "V", "Stop", "Stops playback; Play starts the same track from the beginning.", ShortcutScope.Everywhere, ShortcutAction.Stop),
        new(Keys.Left, "Left", "Seek backward", "Seeks back by the seek step (Settings, default 5 seconds).", ShortcutScope.Everywhere, ShortcutAction.SeekBackward),
        new(Keys.Right, "Right", "Seek forward", "Seeks forward by the seek step.", ShortcutScope.Everywhere, ShortcutAction.SeekForward),
        new(Keys.M, "M", "Mute", "Turns the sound off or back on; the volume is kept. Moving the volume also turns mute off.", ShortcutScope.Everywhere, ShortcutAction.ToggleMute),
        new(Keys.L, "L", "Search files / add files", "Opens the Search window (also \"Add files or folder\"): finds files anywhere on the computer as you type (instantly with Everything, if it is running). Enter plays the selected ones; right-click adds them to the playlist or the queue.", ShortcutScope.Everywhere, ShortcutAction.ShowSearch),
        new(Keys.Control | Keys.L, "Ctrl+L", "Add URL", "Adds a YouTube video or playlist link (a link on the clipboard is filled in).", ShortcutScope.Everywhere, ShortcutAction.AddUrl),
        new(Keys.Control | Keys.S, "Ctrl+S", "Save file", "Saves a copy of the playing track or video (a YouTube track: the downloaded sound). By default it asks where; in Preferences (Player) it can copy to preset folders without asking.", ShortcutScope.Everywhere, ShortcutAction.SaveFile),
        new(Keys.Control | Keys.Z, "Ctrl+Z", "Undo", "Undoes the last change to the playlists or the queue (add, remove, move, sort, clear…); the last few changes are kept.", ShortcutScope.Everywhere, ShortcutAction.Undo),
        new(Keys.Alt | Keys.E, "Alt+E", "Playlist editor", "Shows or hides the playlist editor.", ShortcutScope.Everywhere, ShortcutAction.TogglePlaylistEditor),
        new(Keys.Control | Keys.D, "Ctrl+D", "Double size", "Switches both windows between normal and double size.", ShortcutScope.Everywhere, ShortcutAction.ToggleDoubleSize),
        new(Keys.Control | Keys.P, "Ctrl+P", "Preferences", "Opens the preferences: every setting, page by page, and this list.", ShortcutScope.Everywhere, ShortcutAction.ShowPreferences),
        new(Keys.Control | Keys.T, "Ctrl+T", "Transition properties", "Opens the transition window: playlist weights over time, reset, pause, skip, and the transition settings.", ShortcutScope.Everywhere, ShortcutAction.ShowTransition),
        new(Keys.F1, "F1", "Keyboard shortcuts", "Shows this list.", ShortcutScope.Everywhere, ShortcutAction.ShowShortcuts),
        new(Keys.Alt | Keys.V, "Alt+V", "Video window", "Turns the Video window on or off. While it is on, it opens by itself when a track with video starts; closed, it stays off.", ShortcutScope.Everywhere, ShortcutAction.ToggleVideoWindow),
        new(Keys.Control | Keys.Shift | Keys.K, "Ctrl+Shift+K", "Start/Stop visualization plug-in", "Starts or stops the Winamp visualization plug-in (MilkDrop, AVS, G-Force...) chosen in the main menu, Visualization > Select plug-in. Needs Winamp installed.", ShortcutScope.Everywhere, ShortcutAction.ToggleVisualizationWindow),
        new(Keys.Control | Keys.Oemplus, "Ctrl+Plus", "Audio delay +", "Makes the sound come later than the picture, by the audio delay step (Settings, Video; default 50 ms).", ShortcutScope.Everywhere, ShortcutAction.AudioDelayIncrease),
        new(Keys.Control | Keys.OemMinus, "Ctrl+Minus", "Audio delay −", "Makes the sound come earlier than the picture (for example with Bluetooth headphones).", ShortcutScope.Everywhere, ShortcutAction.AudioDelayDecrease),
        new(Keys.Control | Keys.D0, "Ctrl+0", "Reset audio delay", "Sets the audio delay back to zero.", ShortcutScope.Everywhere, ShortcutAction.AudioDelayReset),
        new(Keys.H, "H", "Subtitle delay +", "Shows the subtitles later, by the subtitle delay step (Settings, Subtitles; default 100 ms).", ShortcutScope.Everywhere, ShortcutAction.SubtitleDelayIncrease),
        new(Keys.G, "G", "Subtitle delay −", "Shows the subtitles earlier.", ShortcutScope.Everywhere, ShortcutAction.SubtitleDelayDecrease),
        new(Keys.Alt | Keys.Enter, "Alt+Enter", "Full screen", "Shows the video on the whole screen (the monitor of the Video window); pressed again, back to the window. Works while the Video window is open.", ShortcutScope.Everywhere, ShortcutAction.ToggleFullscreen),

        new(Keys.Up, "Up", "Volume up", "Raises the volume by 5%.", ShortcutScope.MainWindow, ShortcutAction.VolumeUp),
        new(Keys.Down, "Down", "Volume down", "Lowers the volume by 5%.", ShortcutScope.MainWindow, ShortcutAction.VolumeDown),
        new(Keys.Control | Keys.A, "Ctrl+A", "Always on top", "Keeps all VukinamP windows (main, playlist, Video, Search) above other windows; pressed again, turns it off.", ShortcutScope.MainWindow, ShortcutAction.ToggleAlwaysOnTop),
        new(Keys.None, "Mouse wheel", "Volume", "Changes the volume by 5% per step.", ShortcutScope.MainWindow, ShortcutAction.None),
        new(Keys.None, "Click the time", "Elapsed / remaining", "Switches the display between elapsed and remaining time.", ShortcutScope.MainWindow, ShortcutAction.None),
        new(Keys.None, "Click the transition display", "Transition properties", "The line below the track title shows the playlist weights and the transition time; a click opens the transition window.", ShortcutScope.MainWindow, ShortcutAction.None),
        new(Keys.None, "Drop files", "Play files", "Files, folders or YouTube links dropped on the main window are added to the playlist and played at once.", ShortcutScope.MainWindow, ShortcutAction.None),
        new(Keys.None, "Drag a window", "Snap and dock", "Windows snap to each other and to the screen edges; docked windows move together.", ShortcutScope.MainWindow, ShortcutAction.None),

        new(Keys.None, "Enter / Double-click", "Play track", "Plays the selected track.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Delete", "Remove", "Removes the selected tracks from the playlist (in the queue: from the queue).", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.Q, "Q", "Add to queue", "Adds the selected tracks to the end of the queue.", ShortcutScope.PlaylistEditor, ShortcutAction.Enqueue),
        new(Keys.Shift | Keys.Q, "Shift+Q", "Play next", "Puts the selected tracks at the front of the queue.", ShortcutScope.PlaylistEditor, ShortcutAction.PlayNext),
        new(Keys.None, "Up / Down / PgUp / PgDn / Home / End", "Move selection", "Moves the selection; with Shift, extends it.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Ctrl+Click / Shift+Click", "Select tracks", "Adds one track to the selection, or selects a range.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Ctrl+A", "Select all", "Selects every track in the list.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Alt+Up / Alt+Down", "Move tracks", "Moves the selected tracks one place up or down.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Drag tracks", "Reorder tracks", "Drag selected tracks to a new place in the list.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Drop files", "Add files", "Files, folders or YouTube links dropped on the list are inserted where they are dropped.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Filter box", "Filter playlist", "Click the box below the tabs and type part of a track name to show only matching tracks. Esc clears the filter, Enter plays the first match.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Drag tracks to the queue", "Queue by dragging", "Drag tracks from the playlist to the queue to queue them; drag tracks from the queue to the playlist to take them out of the queue.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Sort button", "Sort playlist", "The button right of the filter box: sorts the playlist at once (title, artist, file name, path, length, reverse, random). The playing track keeps playing.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.Control | Keys.Tab, "Ctrl+Tab", "Next playlist", "Shows the next playlist tab.", ShortcutScope.PlaylistEditor, ShortcutAction.NextPlaylist),
        new(Keys.Control | Keys.Shift | Keys.Tab, "Ctrl+Shift+Tab", "Previous playlist", "Shows the previous playlist tab.", ShortcutScope.PlaylistEditor, ShortcutAction.PreviousPlaylist),
        new(Keys.None, "Drag a tab", "Reorder playlists", "Changes the playlist order, which is the order of the transition.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Drop a folder beside the tabs", "New playlist from a folder", "A folder dropped on the tab row (not on a tab) becomes a new playlist with the folder's name; several folders make several playlists. Dropped on a tab, files go into that playlist.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Double-click a tab", "Rename playlist", "Renames the playlist.", ShortcutScope.PlaylistEditor, ShortcutAction.None),
        new(Keys.None, "Right-click", "Menu", "Opens the menu for the tracks or the playlist under the mouse.", ShortcutScope.PlaylistEditor, ShortcutAction.None),

        new(Keys.Escape, "Esc", "Leave full screen", "Goes back from full screen to the window.", ShortcutScope.VideoWindow, ShortcutAction.ExitFullscreen),
        new(Keys.Up, "Up", "Volume up", "Raises the volume by 5% (also in full screen; the volume is shown on the picture).", ShortcutScope.VideoWindow, ShortcutAction.VolumeUp),
        new(Keys.Down, "Down", "Volume down", "Lowers the volume by 5%.", ShortcutScope.VideoWindow, ShortcutAction.VolumeDown),
        new(Keys.None, "Mouse wheel", "Volume", "Changes the volume by 5% per step.", ShortcutScope.VideoWindow, ShortcutAction.None),
        new(Keys.A, "A", "Aspect ratio", "Switches the picture shape: Auto, 16:9, 4:3, Stretch.", ShortcutScope.VideoWindow, ShortcutAction.CycleAspectRatio),
        new(Keys.Shift | Keys.S, "Shift+S", "Take snapshot", "Saves the current picture as a PNG file in Pictures\\VukinamP.", ShortcutScope.VideoWindow, ShortcutAction.TakeSnapshot),
        new(Keys.Control | Keys.A, "Ctrl+A", "Always on top", "Keeps all VukinamP windows above other windows; pressed again, turns it off (the same setting as in the main window).", ShortcutScope.VideoWindow, ShortcutAction.ToggleAlwaysOnTop),
        new(Keys.None, "Double-click", "Full screen", "Double-click the picture to go to full screen and back.", ShortcutScope.VideoWindow, ShortcutAction.None),
        new(Keys.None, "Move the mouse", "Full screen controls", "In full screen, moving the mouse shows the controls (they hide after 3 seconds).", ShortcutScope.VideoWindow, ShortcutAction.None),
        new(Keys.None, "Right-click", "Menu", "Opens the Video menu: full screen, aspect ratio, audio delay, subtitles, snapshot, always on top, video options.", ShortcutScope.VideoWindow, ShortcutAction.None),
        new(Keys.None, "Drop a subtitle file", "Load subtitles", "A .srt or .vtt file dropped on the picture is shown as the subtitles of the playing video.", ShortcutScope.VideoWindow, ShortcutAction.None),
        new(Keys.None, "Drag the title bar", "Move", "The Video window has one size (next to the main window) or full screen; it snaps to the other windows.", ShortcutScope.VideoWindow, ShortcutAction.None),
        new(Keys.None, "Minimize button", "Minimize", "The button left of × minimizes the Video window to its own taskbar button; the sound keeps playing. Alt+V or the taskbar button brings it back.", ShortcutScope.VideoWindow, ShortcutAction.None),
        new(Keys.None, "Close", "Turn the Video window off", "Closing turns the Video window off: tracks with video play as sound only until you turn it on again (Alt+V or \"Video window\" in the main menu).", ShortcutScope.VideoWindow, ShortcutAction.None),

    ];

    /// <summary>Radnja za taster u prozoru <paramref name="scope"/>; <see cref="ShortcutAction.None"/> kad taster nije prečica.</summary>
    /// <remarks>Plus, minus i 0 sa numeričke tastature rade isto kao obični.</remarks>
    public static ShortcutAction Find(Keys keyData, ShortcutScope scope)
    {
        if (keyData == Keys.None)
        {
            return ShortcutAction.None;
        }

        keyData = NormalizeNumericKeypad(keyData);
        foreach (var shortcut in All)
        {
            if (shortcut.Keys == keyData && shortcut.Action != ShortcutAction.None
                && (shortcut.Scope == ShortcutScope.Everywhere || shortcut.Scope == scope))
            {
                return shortcut.Action;
            }
        }

        return ShortcutAction.None;
    }

    /// <summary>Tekst tastera za meni (npr. "Ctrl+D"); prazno kad radnja nema taster.</summary>
    public static string GetKeyText(ShortcutAction action) =>
        All.FirstOrDefault(shortcut => shortcut.Action == action && shortcut.Keys != Keys.None)?.KeyText ?? string.Empty;

    private static Keys NormalizeNumericKeypad(Keys keyData)
    {
        var modifiers = keyData & Keys.Modifiers;
        return (keyData & Keys.KeyCode) switch
        {
            Keys.Add => modifiers | Keys.Oemplus,
            Keys.Subtract => modifiers | Keys.OemMinus,
            Keys.NumPad0 => modifiers | Keys.D0,
            _ => keyData,
        };
    }
}
