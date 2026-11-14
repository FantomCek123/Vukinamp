namespace VuknamP.UI.PlaylistWindow;

/// <summary>Deo prozora plejliste ispod miša (osim lista i kartica, koje su same kontrole).</summary>
public enum PlaylistWindowPart
{
    /// <summary>Pozadina: ništa se ne dešava.</summary>
    None,

    /// <summary>Naslovna traka: vučenjem se pomera prozor.</summary>
    TitleBar,
    CloseButton,
    AddButton,
    RemoveButton,
    EnqueueButton,
    ListMenuButton,
    ClearQueueButton,

    /// <summary>Dugme za sortiranje, desno od polja filtera.</summary>
    SortButton,
}
