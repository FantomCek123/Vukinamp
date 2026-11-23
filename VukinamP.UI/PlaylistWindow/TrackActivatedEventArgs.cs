using VukinamP.Core.Tracks;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>Pesma koju je korisnik aktivirao u listi (dvoklik ili Enter).</summary>
public sealed class TrackActivatedEventArgs(Track track) : EventArgs
{
    public Track Track { get; } = track;
}
