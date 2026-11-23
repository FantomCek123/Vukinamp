using System.Collections.Immutable;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Ordering;

/// <summary>
/// Ciklus jedne plejliste: koje su pesme odsvirane od početka ciklusa i koja je pesma poslednja izabrana iz nje.
/// Nepromenljiv je; svaka izmena vraća novu instancu (ili istu, ako nema promene).
/// </summary>
/// <remarks>
/// Pesma se ne ponavlja dok se ne odsviraju sve pesme plejliste. Poslednja izabrana pesma je "sidro" za redni
/// redosled: sledeća je prva neodsvirana posle nje, pa i posle promene redosleda u plejlisti.
/// </remarks>
public sealed class PlaylistCycle
{
    public PlaylistCycle(IEnumerable<TrackId> played, TrackId? lastPicked)
    {
        ArgumentNullException.ThrowIfNull(played);

        var builder = ImmutableHashSet.CreateBuilder<TrackId>();
        foreach (var id in played)
        {
            if (id.IsEmpty)
            {
                throw new ArgumentException("Spisak odsviranih pesama ne sme da sadrži prazan TrackId.", nameof(played));
            }

            builder.Add(id);
        }

        if (lastPicked is { IsEmpty: true })
        {
            throw new ArgumentException("Poslednja izabrana pesma ne može imati prazan TrackId.", nameof(lastPicked));
        }

        Played = builder.ToImmutable();
        LastPicked = lastPicked;
    }

    private PlaylistCycle(ImmutableHashSet<TrackId> played, TrackId? lastPicked)
    {
        Played = played;
        LastPicked = lastPicked;
    }

    /// <summary>Nov ciklus: ništa nije odsvirano, nema sidra.</summary>
    public static PlaylistCycle Empty { get; } = new(ImmutableHashSet<TrackId>.Empty, null);

    /// <summary>Pesme odsvirane u ovom ciklusu.</summary>
    public ImmutableHashSet<TrackId> Played { get; }

    /// <summary>Poslednja pesma izabrana iz ove plejliste (sidro za redni redosled); null na početku ciklusa.</summary>
    public TrackId? LastPicked { get; }

    public bool IsEmpty => Played.IsEmpty && LastPicked is null;

    public bool IsPlayed(TrackId trackId) => Played.Contains(trackId);

    /// <summary>True ako plejlista ima bar jednu pesmu koja u ovom ciklusu još nije odsvirana.</summary>
    public bool HasUnplayed(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        foreach (var track in playlist.Tracks)
        {
            if (!Played.Contains(track.Id))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Označava pesmu kao odsviranu. Ako je <paramref name="picked"/> true, pesma je izabrana baš iz ove plejliste
    /// i postaje novo sidro rednog redosleda.
    /// </summary>
    public PlaylistCycle MarkPlayed(TrackId trackId, bool picked)
    {
        if (trackId.IsEmpty)
        {
            throw new ArgumentException("TrackId ne može biti prazan.", nameof(trackId));
        }

        var played = Played.Add(trackId);
        var lastPicked = picked ? trackId : LastPicked;

        return ReferenceEquals(played, Played) && lastPicked == LastPicked
            ? this
            : new PlaylistCycle(played, lastPicked);
    }

    /// <summary>
    /// Usklađuje ciklus sa trenutnim sadržajem plejliste: uklonjene pesme se brišu iz odsviranih,
    /// a sidro se briše ako njegove pesme više nema. Tako ponovo dodata pesma ulazi među neodsvirane.
    /// </summary>
    public PlaylistCycle Reconcile(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        var played = Played;
        foreach (var id in Played)
        {
            if (!playlist.Contains(id))
            {
                played = played.Remove(id);
            }
        }

        var lastPicked = LastPicked is { } anchor && playlist.Contains(anchor) ? LastPicked : null;

        return ReferenceEquals(played, Played) && lastPicked == LastPicked
            ? this
            : new PlaylistCycle(played, lastPicked);
    }
}
