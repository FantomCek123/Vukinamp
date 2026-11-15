namespace VuknamP.UI.Visualization;

/// <summary>Raspored fraktalnog drveća.</summary>
public enum TreeLayout
{
    /// <summary>Jedno drvo iz sredine dna.</summary>
    Lone,

    /// <summary>Dva drveta, levo i desno.</summary>
    Twin,

    /// <summary>Šest drveća iz sredine na sve strane (pahulja).</summary>
    Radial,
}
