namespace VuknamP.UI.Visualization;

/// <summary>Da li se oblik crta i u ogledalu (kaleidoskop).</summary>
public enum VisualizerSymmetry
{
    None,

    /// <summary>Levo i desno kao u ogledalu.</summary>
    MirrorLeftRight,

    /// <summary>Gore i dole kao u ogledalu.</summary>
    MirrorTopBottom,

    /// <summary>Sve četiri četvrtine (kaleidoskop).</summary>
    Quad,
}
