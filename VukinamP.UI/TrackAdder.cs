using VukinamP.Core.Importing;
using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Sources.Metadata;

namespace VukinamP.UI;

/// <summary>
/// Dodavanje pesama za oba prozora: dijalog "Add", dijalog "Add URL" (YouTube) i prevučeni fajlovi, folderi i linkovi.
/// Pesme idu u plejlistu bez prekida onoga što svira (ako ništa ne svira, puštanje kreće); prevučene u glavni prozor
/// puštaju se odmah. Izuzetak je jedna YouTube pesma (iz bilo kog od tih puteva): ona ide na vrh queue-a, da svira
/// sledeća, i odmah se skida u pozadini; ako ništa ne svira, pušta se odmah. Metapodaci lokalnih pesama (naslov,
/// izvođač, trajanje) se učitavaju u pozadini, posle dodavanja.
/// </summary>
/// <param name="setBusy">Natpis u glavnom prozoru dok se link čita sa YouTube-a (traje nekoliko sekundi); null ga sklanja.</param>
/// <param name="notify">Kratko obaveštenje u glavnom prozoru (npr. koja pesma svira sledeća).</param>
/// <param name="prefetcher">Skida YouTube pesmu stavljenu na vrh queue-a unapred, da krene bez čekanja.</param>
internal sealed class TrackAdder(
    IPlayer player,
    ITrackImporter importer,
    TrackMetadataLoader metadata,
    Func<PlaylistId?> getTarget,
    Action<string?> setBusy,
    Action<string> notify,
    IMediaPrefetcher prefetcher)
{
    private const string LoadingLinkNotice = "Loading from YouTube…";
    private const string PlayNextNotice = "Next: ";

    private bool _isPicking;

    /// <summary>Dijalog "Add": pesme na kraj izabrane plejliste.</summary>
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
            AddToPlaylist(await TrackPicker.PickAsync(owner, importer), playlistId: null, insertIndex: null);
        }
        finally
        {
            _isPicking = false;
        }
    }

    /// <summary>
    /// Dijalog "Add URL": jedan video ide na vrh queue-a (vidi opis klase); plejlista sa YouTube-a ide na kraj izabrane
    /// plejliste, a ako ništa ne svira, odmah svira njena prva pesma.
    /// </summary>
    public async void AddUrl(IWin32Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (_isPicking)
        {
            return;
        }

        _isPicking = true;
        try
        {
            if (TrackPicker.AskUrl(owner) is { } url)
            {
                var tracks = await ImportAsync(owner, [url]);
                if (TryPlayNext(tracks))
                {
                    return;
                }

                var isStopped = player.Snapshot.Status == PlayerStatus.Stopped;
                if (AddToPlaylist(tracks, playlistId: null, insertIndex: null, startIfStopped: false) is { } target && isStopped)
                {
                    player.PlayTrack(tracks[0], target);
                }
            }
        }
        finally
        {
            _isPicking = false;
        }
    }

    /// <summary>Prevučeno u listu plejliste: pesme se umeću na mesto <paramref name="insertIndex"/> (null je kraj).</summary>
    public async void AddPaths(IWin32Window owner, IReadOnlyList<string> paths, PlaylistId? playlistId, int? insertIndex)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var tracks = await ImportAsync(owner, paths);
        if (!TryPlayNext(tracks))
        {
            AddToPlaylist(tracks, playlistId, insertIndex);
        }
    }

    /// <summary>
    /// Prevučeno na prazan deo trake sa karticama: svaki folder postaje nova plejlista sa imenom foldera (fajlovi i
    /// linkovi uz njih jedna plejlista, vidi <see cref="PlaylistWindow.DroppedPlaylistGroups"/>). Folder bez pesama ne
    /// pravi plejlistu. <paramref name="created"/> dobija Id svake nove plejliste, neposredno pre nego što se doda.
    /// </summary>
    public async void AddPathsAsNewPlaylists(IWin32Window owner, IReadOnlyList<string> paths, Action<PlaylistId> created)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(created);

        foreach (var group in PlaylistWindow.DroppedPlaylistGroups.Create(paths, Directory.Exists))
        {
            var tracks = await ImportAsync(owner, group.Sources);
            if (tracks.Count == 0)
            {
                continue;
            }

            // Prozor plejliste prvo saznaje Id (da prikaže novu karticu čim stigne), pa se plejlista dodaje.
            var playlist = Playlist.Create(group.Name).AddRange(tracks);
            created(playlist.Id);
            player.AddPlaylist(playlist);
            metadata.Enqueue(tracks);

            if (player.Snapshot.Status == PlayerStatus.Stopped)
            {
                player.Play();
            }
        }
    }

    /// <summary>Prevučeno u glavni prozor: pesme se dodaju u izabranu plejlistu, a prva odmah svira.</summary>
    public async void PlayPaths(IWin32Window owner, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var tracks = await ImportAsync(owner, paths);
        if (!TryPlayNext(tracks) && AddToPlaylist(tracks, playlistId: null, insertIndex: null, startIfStopped: false) is { } target)
        {
            player.PlayTrack(tracks[0], target);
        }
    }

    /// <summary>Prevučeno u queue: pesme idu na kraj reda.</summary>
    public async void EnqueuePaths(IWin32Window owner, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var tracks = await ImportAsync(owner, paths);
        if (TryPlayNext(tracks))
        {
            return;
        }

        foreach (var track in tracks)
        {
            player.Enqueue(track);
        }

        metadata.Enqueue(tracks);
    }

    /// <summary>Učitava metapodatke pesama koje su dodate drugim putem (npr. iz M3U fajla).</summary>
    public void LoadMetadata(IEnumerable<Track> tracks) => metadata.Enqueue(tracks);

    /// <summary>
    /// Jedna YouTube pesma: ako ništa ne svira, pušta se odmah; inače ide na vrh queue-a (svira sledeća, bez prekida
    /// trenutne) i odmah se skida u pozadini. Vraća false kad pravilo ne važi (lokalne pesme, više pesama odjednom).
    /// </summary>
    private bool TryPlayNext(IReadOnlyList<Track> tracks)
    {
        if (tracks is not [{ Location: YouTubeLocation } track])
        {
            return false;
        }

        if (player.Snapshot.Status == PlayerStatus.Stopped)
        {
            player.PlayTrack(track);
            return true;
        }

        player.PlayNext(track);
        prefetcher.Prefetch(track.Location);
        notify(PlayNextNotice + PlaylistWindow.TrackRowText.GetName(track));
        return true;
    }

    private async Task<IReadOnlyList<Track>> ImportAsync(IWin32Window owner, IReadOnlyList<string> sources)
    {
        var hasLinks = sources.Any(source => !string.IsNullOrWhiteSpace(source) && !Path.IsPathFullyQualified(source));
        if (hasLinks)
        {
            setBusy(LoadingLinkNotice);
        }

        try
        {
            return await TrackPicker.ImportAsync(owner, importer, sources);
        }
        finally
        {
            if (hasLinks)
            {
                setBusy(null);
            }
        }
    }

    // Vraća plejlistu u koju su pesme dodate, ili null kad nema ni pesama ni plejliste.
    private PlaylistId? AddToPlaylist(IReadOnlyList<Track> tracks, PlaylistId? playlistId, int? insertIndex, bool startIfStopped = true)
    {
        var snapshot = player.Snapshot;
        if (tracks.Count == 0 || snapshot.Playlists.IsEmpty)
        {
            return null;
        }

        // Zadata plejlista, pa izabrana kartica; ako je u međuvremenu uklonjena, prva.
        var requested = playlistId ?? getTarget();
        var target = requested is { } id && snapshot.Playlists.Contains(id) ? id : snapshot.Playlists[0].Id;
        var count = snapshot.Playlists.TryGet(target, out var playlist) ? playlist.Count : 0;

        player.AddTracks(target, tracks);
        if (insertIndex is { } index && index < count)
        {
            player.MoveTracks(target, [.. tracks.Select(track => track.Id)], index);
        }

        metadata.Enqueue(tracks);

        if (startIfStopped && snapshot.Status == PlayerStatus.Stopped)
        {
            player.Play();
        }

        return target;
    }
}
