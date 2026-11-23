namespace VukinamP.UI.Saving;

/// <summary>Kuda Ctrl+S ("Save file…") čuva kopiju fajla koji svira.</summary>
public enum SaveFileMode
{
    /// <summary>Svaki put pita (dijalog "Save as"); podrazumevano.</summary>
    AskWhere,

    /// <summary>Bez pitanja, u sve foldere iz podešavanja "Save to folders".</summary>
    PresetFolders,
}
