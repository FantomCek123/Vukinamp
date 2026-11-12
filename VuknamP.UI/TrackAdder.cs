using VuknamP.Core.Playlists;
using VuknamP.Playback.Player;

namespace VuknamP.UI;

/// <summary>
/// "Dodaj…" za oba prozora: pita korisnika za fajlove ili folder (<see cref="TrackPicker"/>), dodaje pesme na kraj
/// ciljne plejliste bez prekida onoga što svira, a ako ništa ne svira, puštanje kreće.
/// </summary>
internal sealed class TrackAdder(IPlayer player, Func<PlaylistId?> getTarget)
{
    private bool _isPicking;

    public async void Add(IWin32Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (_isPicking)
        {
            return;
        }

        _isPicking = true;
        try
        {
            var tracks = await TrackPicker.PickAsync(owner);
            if (tracks.Count == 0)
            {
                return;
            }

            var snapshot = player.Snapshot;
            if (snapshot.Playlists.IsEmpty)
            {
                return;
            }

            // Ciljna plejlista je izabrana kartica; ako je u međuvremenu uklonjena, prva.
            var target = getTarget() is { } id && snapshot.Playlists.Contains(id) ? id : snapshot.Playlists[0].Id;
            player.AddTracks(target, tracks);
            if (snapshot.Status == PlayerStatus.Stopped)
            {
                player.Play();
            }
        }
        finally
        {
            _isPicking = false;
        }
    }
}
