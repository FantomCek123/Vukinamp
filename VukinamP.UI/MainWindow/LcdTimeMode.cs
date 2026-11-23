namespace VukinamP.UI.MainWindow;

/// <summary>Šta LCD prikazuje; klik na vreme prebacuje.</summary>
public enum LcdTimeMode
{
    Elapsed,

    /// <summary>Preostalo vreme sa minusom; bez poznatog trajanja prikazuje se proteklo.</summary>
    Remaining,
}
