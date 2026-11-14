namespace VuknamP.UI.Shortcuts;

/// <summary>Radnja koju prečica pokreće. <see cref="None"/> je opis koji prozor obrađuje sam (miš, kretanje kroz listu).</summary>
public enum ShortcutAction
{
    None,
    Previous,
    Play,
    Pause,
    Stop,
    Next,
    SeekBackward,
    SeekForward,
    VolumeUp,
    VolumeDown,
    AddFiles,
    AddUrl,
    TogglePlaylistEditor,
    ToggleDoubleSize,
    ShowShortcuts,
    ShowPreferences,
    ShowTransition,
    Enqueue,
    PlayNext,
    NextPlaylist,
    PreviousPlaylist,
    ToggleMute,
    ToggleAlwaysOnTop,
    ShowSearch,
    FocusFilter,
}
