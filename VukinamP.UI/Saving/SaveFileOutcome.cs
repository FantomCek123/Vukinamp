namespace VukinamP.UI.Saving;

/// <summary>Šta se desilo sa kopijom na jednom mestu.</summary>
public enum SaveFileOutcome
{
    /// <summary>Fajl je kopiran.</summary>
    Copied,

    /// <summary>Isti fajl (isto ime i veličina, ili baš izvorni fajl) je već bio tamo; ništa nije kopirano.</summary>
    AlreadyThere,

    /// <summary>Kopiranje nije uspelo (disk pun, nema prava, disk izvađen…).</summary>
    Failed,
}
