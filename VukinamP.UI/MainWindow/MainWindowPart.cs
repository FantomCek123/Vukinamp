namespace VukinamP.UI.MainWindow;

/// <summary>Deo glavnog prozora ispod miša.</summary>
public enum MainWindowPart
{
    /// <summary>Pozadina: vučenjem se pomera prozor.</summary>
    None,
    TitleBar,
    MenuButton,
    MinimizeButton,
    CloseButton,

    /// <summary>LCD vreme: klik prebacuje proteklo i preostalo vreme.</summary>
    Time,

    /// <summary>Displej tranzicije: klik otvara prozor "Transition properties".</summary>
    Transition,
    Volume,
    Balance,
    PositionBar,
    Previous,
    Play,
    Pause,
    Stop,
    Next,
    Eject,
    Shuffle,
    Repeat,

    /// <summary>Dugme "PL": prozor plejliste.</summary>
    Playlist,

    /// <summary>Displej vizuelizacije: klik menja spektar, osciloskop i isključeno.</summary>
    Visualization,
}
