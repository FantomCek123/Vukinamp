using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using VukinamP.Core.Tracks;

namespace VukinamP.Playback.Playlists;

/// <summary>
/// Uređen spisak pesama bez duplikata po <see cref="TrackId"/>, sa brzim traženjem po Id-ju.
/// Zajednička osnova za <see cref="Playlist"/> i queue. Nepromenljiv je: svaka izmena vraća novu instancu
/// (ili istu, ako nema promene).
/// </summary>
public sealed class UniqueTrackList
{
    public const int NotFoundIndex = -1;

    private readonly FrozenDictionary<TrackId, int> _indexById;

    /// <summary>Pravi spisak; ponovljene pesme (isti <see cref="TrackId"/>) se odbacuju, ostaje prva.</summary>
    public UniqueTrackList(IEnumerable<Track> tracks)
    {
        Items = Deduplicate(tracks);
        _indexById = BuildIndex(Items);
    }

    private UniqueTrackList(ImmutableArray<Track> uniqueItems, FrozenDictionary<TrackId, int> indexById)
    {
        Items = uniqueItems;
        _indexById = indexById;
    }

    public static UniqueTrackList Empty { get; } =
        new(ImmutableArray<Track>.Empty, FrozenDictionary<TrackId, int>.Empty);

    public ImmutableArray<Track> Items { get; }

    public int Count => Items.Length;

    public bool IsEmpty => Items.IsEmpty;

    public bool Contains(TrackId trackId) => _indexById.ContainsKey(trackId);

    /// <summary>Pozicija pesme ili <see cref="NotFoundIndex"/>.</summary>
    public int IndexOf(TrackId trackId) => _indexById.TryGetValue(trackId, out var index) ? index : NotFoundIndex;

    public bool TryGetTrack(TrackId trackId, [NotNullWhen(true)] out Track? track)
    {
        if (_indexById.TryGetValue(trackId, out var index))
        {
            track = Items[index];
            return true;
        }

        track = null;
        return false;
    }

    /// <summary>Dodaje pesmu na kraj; ako je već u spisku, ne radi ništa.</summary>
    public UniqueTrackList Add(Track track) => Insert(Count, track);

    /// <summary>Dodaje pesme na kraj; one koje su već u spisku se preskaču.</summary>
    public UniqueTrackList AddRange(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        var builder = Items.ToBuilder();
        var seen = new HashSet<TrackId>(_indexById.Keys);

        foreach (var track in tracks)
        {
            if (track is null)
            {
                throw new ArgumentException("Spisak pesama ne sme da sadrži null.", nameof(tracks));
            }

            if (seen.Add(track.Id))
            {
                builder.Add(track);
            }
        }

        return builder.Count == Count ? this : WithUniqueItems(builder.ToImmutable());
    }

    /// <summary>Ubacuje pesmu na zadatu poziciju; ako je već u spisku, ne radi ništa.</summary>
    public UniqueTrackList Insert(int index, Track track)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, Count);

        return Contains(track.Id) ? this : WithUniqueItems(Items.Insert(index, track));
    }

    /// <summary>Uklanja pesmu; nepoznata pesma se ignoriše.</summary>
    public UniqueTrackList Remove(TrackId trackId)
    {
        var index = IndexOf(trackId);

        return index == NotFoundIndex ? this : RemoveAt(index);
    }

    public UniqueTrackList RemoveAt(int index)
    {
        ValidateIndex(index);

        return Count == 1 ? Empty : WithUniqueItems(Items.RemoveAt(index));
    }

    /// <summary>Premešta pesmu tako da posle izmene bude na poziciji <paramref name="toIndex"/>.</summary>
    public UniqueTrackList Move(int fromIndex, int toIndex)
    {
        ValidateIndex(fromIndex);
        ValidateIndex(toIndex);

        if (fromIndex == toIndex)
        {
            return this;
        }

        var track = Items[fromIndex];
        return WithUniqueItems(Items.RemoveAt(fromIndex).Insert(toIndex, track));
    }

    /// <summary>Uklanja sve navedene pesme odjednom; nepoznate se ignorišu.</summary>
    public UniqueTrackList RemoveRange(IEnumerable<TrackId> trackIds)
    {
        ArgumentNullException.ThrowIfNull(trackIds);

        var removed = trackIds.ToHashSet();
        if (removed.Count == 0 || !removed.Overlaps(_indexById.Keys))
        {
            return this;
        }

        var kept = Items.Where(track => !removed.Contains(track.Id)).ToImmutableArray();
        return kept.IsEmpty ? Empty : WithUniqueItems(kept);
    }

    /// <summary>
    /// Premešta više pesama odjednom, sa održanim međusobnim redosledom, tako da stignu ispred pesme koja je pre izmene
    /// bila na poziciji <paramref name="insertIndex"/> (0 do <see cref="Count"/>; <see cref="Count"/> znači na kraj).
    /// Nepoznate pesme se ignorišu.
    /// </summary>
    public UniqueTrackList MoveRange(IEnumerable<TrackId> trackIds, int insertIndex)
    {
        ArgumentNullException.ThrowIfNull(trackIds);
        ArgumentOutOfRangeException.ThrowIfNegative(insertIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(insertIndex, Count);

        var moved = trackIds.ToHashSet();
        var movedTracks = new List<Track>();
        var remaining = new List<Track>(Count);
        var movedBeforeInsert = 0;

        for (var i = 0; i < Items.Length; i++)
        {
            var track = Items[i];
            if (moved.Contains(track.Id))
            {
                movedTracks.Add(track);
                if (i < insertIndex)
                {
                    movedBeforeInsert++;
                }
            }
            else
            {
                remaining.Add(track);
            }
        }

        if (movedTracks.Count == 0)
        {
            return this;
        }

        remaining.InsertRange(insertIndex - movedBeforeInsert, movedTracks);

        // Isti redosled nije izmena: vraća se ista instanca.
        return remaining.SequenceEqual(Items) ? this : WithUniqueItems([.. remaining]);
    }

    /// <summary>
    /// Iste pesme u novom redosledu (sortiranje). Spisak mora da sadrži tačno iste pesme (po Id-ju), svaku jednom;
    /// isti redosled vraća istu instancu.
    /// </summary>
    /// <exception cref="ArgumentException">Spisak nema iste pesme.</exception>
    public UniqueTrackList Reorder(IReadOnlyList<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        var seen = new HashSet<TrackId>();
        if (tracks.Count != Count || tracks.Any(track => track is null || !Contains(track.Id) || !seen.Add(track.Id)))
        {
            throw new ArgumentException("Novi redosled mora da sadrži tačno iste pesme.", nameof(tracks));
        }

        return tracks.SequenceEqual(Items) ? this : WithUniqueItems([.. tracks]);
    }

    /// <summary>Menja podatke pesme sa istim Id-jem (npr. metapodatke), na istoj poziciji. Nepoznata pesma se ignoriše.</summary>
    public UniqueTrackList Update(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);

        var index = IndexOf(track.Id);
        if (index == NotFoundIndex || Items[index] == track)
        {
            return this;
        }

        // Id i pozicija ostaju isti, pa indeks može da se deli.
        return new UniqueTrackList(Items.SetItem(index, track), _indexById);
    }

    /// <summary>Menja podatke više pesama odjednom (npr. metapodatke učitane u pozadini), na istim pozicijama.</summary>
    public UniqueTrackList UpdateRange(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        ImmutableArray<Track>.Builder? builder = null;
        foreach (var track in tracks)
        {
            ArgumentNullException.ThrowIfNull(track, nameof(tracks));

            var index = IndexOf(track.Id);
            if (index == NotFoundIndex || Items[index] == track)
            {
                continue;
            }

            builder ??= Items.ToBuilder();
            builder[index] = track;
        }

        // Id-jevi i pozicije ostaju isti, pa indeks može da se deli.
        return builder is null ? this : new UniqueTrackList(builder.MoveToImmutable(), _indexById);
    }

    public UniqueTrackList Clear() => IsEmpty ? this : Empty;

    private static UniqueTrackList WithUniqueItems(ImmutableArray<Track> uniqueItems) =>
        new(uniqueItems, BuildIndex(uniqueItems));

    private void ValidateIndex(int index, [CallerArgumentExpression(nameof(index))] string? paramName = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index, paramName);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count, paramName);
    }

    private static ImmutableArray<Track> Deduplicate(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        var seen = new HashSet<TrackId>();
        var builder = ImmutableArray.CreateBuilder<Track>();

        foreach (var track in tracks)
        {
            if (track is null)
            {
                throw new ArgumentException("Spisak pesama ne sme da sadrži null.", nameof(tracks));
            }

            if (seen.Add(track.Id))
            {
                builder.Add(track);
            }
        }

        return builder.ToImmutable();
    }

    private static FrozenDictionary<TrackId, int> BuildIndex(ImmutableArray<Track> uniqueItems)
    {
        var index = new Dictionary<TrackId, int>(uniqueItems.Length);

        for (var i = 0; i < uniqueItems.Length; i++)
        {
            index.Add(uniqueItems[i].Id, i);
        }

        return index.ToFrozenDictionary();
    }
}
