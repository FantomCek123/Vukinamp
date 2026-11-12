using VuknamP.Core.Importing;
using VuknamP.Core.Playlists;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Player;
using VuknamP.Sources.Metadata;

namespace VuknamP.UI;

/// <summary>
/// Dodavanje pesama za oba prozora: dijalog "Add" i prevučeni fajlovi i folderi. Pesme idu u plejlistu bez prekida onoga
/// što svira (ako ništa ne svira, puštanje kreće); prevučene u glavni prozor puštaju se odmah. Metapodaci (naslov,
/// izvođač, trajanje) se učitavaju u pozadini, posle dodavanja.
/// </summary>
internal sealed class TrackAdder(IPlayer player, ITrackImporter importer, TrackMetadataLoader metadata, Func<PlaylistId?> getTarget)
{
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

    /// <summary>Prevučeno u listu plejliste: pesme se umeću na mesto <paramref name="insertIndex"/> (null je kraj).</summary>
    public async void AddPaths(IWin32Window owner, IReadOnlyList<string> paths, PlaylistId? playlistId, int? insertIndex)
    {
        ArgumentNullException.ThrowIfNull(owner);

        AddToPlaylist(await TrackPicker.ImportAsync(owner, importer, paths), playlistId, insertIndex);
    }

    /// <summary>Prevučeno u glavni prozor: pesme se dodaju u izabranu plejlistu, a prva odmah svira.</summary>
    public async void PlayPaths(IWin32Window owner, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var tracks = await TrackPicker.ImportAsync(owner, importer, paths);
        if (AddToPlaylist(tracks, playlistId: null, insertIndex: null, startIfStopped: false) is { } target)
        {
            player.PlayTrack(tracks[0], target);
        }
    }

    /// <summary>Prevučeno u queue: pesme idu na kraj reda.</summary>
    public async void EnqueuePaths(IWin32Window owner, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var tracks = await TrackPicker.ImportAsync(owner, importer, paths);
        foreach (var track in tracks)
        {
            player.Enqueue(track);
        }

        metadata.Enqueue(tracks);
    }

    /// <summary>Učitava metapodatke pesama koje su dodate drugim putem (npr. iz M3U fajla).</summary>
    public void LoadMetadata(IEnumerable<Track> tracks) => metadata.Enqueue(tracks);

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
