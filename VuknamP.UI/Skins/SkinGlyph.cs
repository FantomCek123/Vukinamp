namespace VuknamP.UI.Skins;

/// <summary>Simbol na malom dugmetu prozora plejliste (umesto natpisa; naziv je u opisu koji iskače).</summary>
public enum SkinGlyph
{
    /// <summary>"+": dodaj pesme ili novu plejlistu.</summary>
    Add,

    /// <summary>"−": ukloni izabrane pesme.</summary>
    Remove,

    /// <summary>Strelica u spisak: dodaj izabrane u queue.</summary>
    Enqueue,

    /// <summary>Tri crte: meni.</summary>
    Menu,

    /// <summary>"×": isprazni.</summary>
    Clear,

    /// <summary>Crte sve kraće sa strelicom nadole: sortiraj plejlistu.</summary>
    Sort,

    /// <summary>Četiri ugla okrenuta napolje: ceo ekran (prozor "Video").</summary>
    Fullscreen,

    /// <summary>Četiri ugla okrenuta unutra: nazad u prozor sa celog ekrana.</summary>
    Windowed,

    /// <summary>Mali pravougaonik: veličina videa (1×).</summary>
    NormalSize,

    /// <summary>Veliki pravougaonik: dvostruka veličina videa (2×).</summary>
    DoubleSize,
}
