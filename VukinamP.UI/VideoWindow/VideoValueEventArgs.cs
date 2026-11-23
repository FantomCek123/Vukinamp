namespace VukinamP.UI.VideoWindow;

/// <summary>Vrednost koju je korisnik izabrao u prozoru "Video" (udeo pozicije za premotavanje, glasnoća).</summary>
public sealed class VideoValueEventArgs(double value) : EventArgs
{
    public double Value { get; } = value;
}
