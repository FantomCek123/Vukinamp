namespace VukinamP.UI.WinampVisualization;

/// <summary>Ishod pokretanja Winamp vizualizacije.</summary>
public enum WinampVisStartResult
{
    Started,

    /// <summary>Winamp nije instaliran na ovom računaru.</summary>
    WinampNotFound,

    /// <summary>Winamp je instaliran, ali nema vizualizacione dodatke.</summary>
    NoPlugins,

    /// <summary>Pomoćni program nedostaje ili ne može da se pokrene.</summary>
    HostFailed,
}
