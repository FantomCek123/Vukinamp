using System.Collections.Immutable;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Ordering;

/// <summary>
/// Ciklusi svih plejlisti i spisak nedavno odsviranih pesama (anti-repeat). Nepromenljivo je i deo je stanja sesije;
/// politike redosleda ga samo čitaju, a izmene vraćaju novu instancu.
/// </summary>
/// <remarks>
/// <para>
/// Plejlista bez zapisa ima prazan (nov) ciklus, pa dodata plejlista automatski kreće od praznog ciklusa.
/// Prazni ciklusi se ne čuvaju.
/// </para>
/// <para>
/// Posle svake izmene skupa plejlisti pozivalac mora da pozove <see cref="Reconcile"/>: tako se uklonjene pesme brišu
/// iz odsviranih, a uklonjene plejliste gube svoje stanje.
/// </para>
/// </remarks>
public sealed class PlaybackCycles
{
    public PlaybackCycles(IEnumerable<KeyValuePair<PlaylistId, PlaylistCycle>> cycles, RecentTracks recent)
    {
        ArgumentNullException.ThrowIfNull(cycles);
        ArgumentNullException.ThrowIfNull(recent);

        var builder = ImmutableDictionary.CreateBuilder<PlaylistId, PlaylistCycle>();
        foreach (var (id, cycle) in cycles)
        {
            if (id.IsEmpty)
            {
                throw new ArgumentException("Ciklus ne može da pripada praznom PlaylistId-ju.", nameof(cycles));
            }

            if (cycle is null)
            {
                throw new ArgumentException($"Ciklus plejliste {id} je null.", nameof(cycles));
            }

            if (builder.ContainsKey(id))
            {
                throw new ArgumentException($"Ciklus plejliste {id} se ponavlja.", nameof(cycles));
            }

            if (!cycle.IsEmpty)
            {
                builder.Add(id, cycle);
            }
        }

        Cycles = builder.ToImmutable();
        Recent = recent;
    }

    private PlaybackCycles(ImmutableDictionary<PlaylistId, PlaylistCycle> cycles, RecentTracks recent)
    {
        Cycles = cycles;
        Recent = recent;
    }

    public static PlaybackCycles Empty { get; } =
        new(ImmutableDictionary<PlaylistId, PlaylistCycle>.Empty, RecentTracks.Empty);

    /// <summary>Neprazni ciklusi po plejlisti.</summary>
    public ImmutableDictionary<PlaylistId, PlaylistCycle> Cycles { get; }

    /// <summary>Nedavno odsvirane pesme iz svih plejlisti.</summary>
    public RecentTracks Recent { get; }

    /// <summary>Ciklus plejliste; za plejlistu bez zapisa <see cref="PlaylistCycle.Empty"/>.</summary>
    public PlaylistCycle GetCycle(PlaylistId playlistId) =>
        Cycles.TryGetValue(playlistId, out var cycle) ? cycle : PlaylistCycle.Empty;

    /// <summary>
    /// Označava pesmu kao odsviranu u svim plejlistama skupa u kojima se nalazi i dodaje je u nedavne.
    /// </summary>
    /// <param name="trackId">Odsvirana pesma.</param>
    /// <param name="playlists">Trenutni skup plejlisti.</param>
    /// <param name="pickedFrom">
    /// Plejlista iz koje je pesma automatski izabrana; samo njoj se pomera sidro rednog redosleda.
    /// Null kad pesma nije izabrana iz plejliste (npr. ručno dodata u queue).
    /// </param>
    public PlaybackCycles MarkPlayed(TrackId trackId, PlaylistSet playlists, PlaylistId? pickedFrom = null)
    {
        if (trackId.IsEmpty)
        {
            throw new ArgumentException("TrackId ne može biti prazan.", nameof(trackId));
        }

        ArgumentNullException.ThrowIfNull(playlists);

        if (pickedFrom is { } sourceId &&
            (!playlists.TryGet(sourceId, out var source) || !source.Contains(trackId)))
        {
            throw new ArgumentException(
                $"Plejlista {sourceId} nije u skupu ili ne sadrži pesmu {trackId}.", nameof(pickedFrom));
        }

        var cycles = Cycles;
        foreach (var playlist in playlists.PlaylistsContaining(trackId))
        {
            var picked = playlist.Id == pickedFrom;
            var current = GetCycle(playlist.Id);
            var updated = current.MarkPlayed(trackId, picked);
            if (!ReferenceEquals(updated, current))
            {
                cycles = cycles.SetItem(playlist.Id, updated);
            }
        }

        return With(cycles, Recent.Add(trackId));
    }

    /// <summary>Počinje nov ciklus samo za jednu plejlistu (ništa odsvirano, bez sidra).</summary>
    public PlaybackCycles RestartCycle(PlaylistId playlistId) => With(Cycles.Remove(playlistId), Recent);

    /// <summary>Počinje nov ciklus za sve plejliste; nedavne pesme ostaju, pa anti-repeat i dalje važi.</summary>
    public PlaybackCycles RestartAll() => With(Cycles.Clear(), Recent);

    /// <summary>
    /// Usklađuje cikluse sa skupom plejlisti: briše stanje uklonjenih plejlisti i uklonjenih pesama.
    /// Promena redosleda pesama ili plejlisti ne menja cikluse.
    /// </summary>
    public PlaybackCycles Reconcile(PlaylistSet playlists)
    {
        ArgumentNullException.ThrowIfNull(playlists);

        var cycles = Cycles;
        foreach (var (id, cycle) in Cycles)
        {
            if (!playlists.TryGet(id, out var playlist))
            {
                cycles = cycles.Remove(id);
                continue;
            }

            var reconciled = cycle.Reconcile(playlist);
            if (reconciled.IsEmpty)
            {
                cycles = cycles.Remove(id);
            }
            else if (!ReferenceEquals(reconciled, cycle))
            {
                cycles = cycles.SetItem(id, reconciled);
            }
        }

        return With(cycles, Recent);
    }

    private PlaybackCycles With(ImmutableDictionary<PlaylistId, PlaylistCycle> cycles, RecentTracks recent) =>
        ReferenceEquals(cycles, Cycles) && ReferenceEquals(recent, Recent)
            ? this
            : new PlaybackCycles(cycles, recent);
}
