namespace VuknamP.UI.Shortcuts;

/// <summary>Gde prečica radi.</summary>
public enum ShortcutScope
{
    /// <summary>U glavnom prozoru, prozoru plejliste, prozoru "Video" i prozoru "Visualization".</summary>
    Everywhere,
    MainWindow,
    PlaylistEditor,
    VideoWindow,

    /// <summary>Prozor "Visualization" (u njemu rade i prečice glavnog prozora).</summary>
    VisualizationWindow,
}
