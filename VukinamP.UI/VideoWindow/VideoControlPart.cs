namespace VukinamP.UI.VideoWindow;

/// <summary>Deo trake sa komandama na celom ekranu.</summary>
public enum VideoControlPart
{
    None,

    /// <summary>Pozadina trake (miš je iznad trake, ali ne iznad dugmeta).</summary>
    Bar,
    Previous,
    PlayPause,
    Stop,
    Next,
    PositionBar,
    Volume,

    /// <summary>Nazad u prozor ("window size").</summary>
    WindowButton,
}
