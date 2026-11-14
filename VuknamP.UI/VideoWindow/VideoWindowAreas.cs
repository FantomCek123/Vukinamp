namespace VuknamP.UI.VideoWindow;

/// <summary>Delovi prozora "Video" u pikselima skina (<see cref="VideoWindowLayout.Compute"/>).</summary>
public sealed record VideoWindowAreas
{
    public required Rectangle TitleBar { get; init; }

    public required Rectangle CloseButton { get; init; }

    /// <summary>Minimizovanje (levo od dugmeta za zatvaranje); prozor ostaje na traci zadataka.</summary>
    public required Rectangle MinimizeButton { get; init; }

    /// <summary>Prostor za sliku, između naslovne i donje trake.</summary>
    public required Rectangle Video { get; init; }

    /// <summary>Uska donja traka, kao u Winampu.</summary>
    public required Rectangle BottomBar { get; init; }

    public required Rectangle FullscreenButton { get; init; }

    public required Rectangle NormalSizeButton { get; init; }

    public required Rectangle DoubleSizeButton { get; init; }

    public required Rectangle MenuButton { get; init; }

    /// <summary>Opis snimka (kodek, rezolucija, slika/s), desno od dugmadi.</summary>
    public required Rectangle Info { get; init; }
}
