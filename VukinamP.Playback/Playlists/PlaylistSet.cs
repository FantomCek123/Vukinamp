using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;

namespace VukinamP.Playback.Playlists;

/// <summary>
/// Uređen skup plejlisti. Redosled je redosled tranzicije (P1, P2, P3...).
/// Nepromenljiv je: svaka izmena vraća novu instancu (ili istu, ako nema promene).
/// </summary>
public sealed class PlaylistSet
{
    public const int NotFoundIndex = -1;

    /// <summary>Pravi skup; dve plejliste sa istim Id-jem nisu dozvoljene.</summary>
    public PlaylistSet(IEnumerable<Playlist> playlists)
    {
        ArgumentNullException.ThrowIfNull(playlists);

        var array = playlists.ToImmutableArray();
        var seen = new HashSet<PlaylistId>();

        foreach (var playlist in array)
        {
            if (playlist is null)
            {
                throw new ArgumentException("Spisak plejlisti ne sme da sadrži null.", nameof(playlists));
            }

            if (!seen.Add(playlist.Id))
            {
                throw new ArgumentException($"Plejlista sa Id-jem {playlist.Id} se ponavlja.", nameof(playlists));
            }
        }

        Playlists = array;
    }

    public static PlaylistSet Empty { get; } = new([]);

    public ImmutableArray<Playlist> Playlists { get; }

    public int Count => Playlists.Length;

    public bool IsEmpty => Playlists.IsEmpty;

    public Playlist this[int index] => Playlists[index];

    public bool Contains(PlaylistId id) => IndexOf(id) != NotFoundIndex;

    /// <summary>Pozicija plejliste ili <see cref="NotFoundIndex"/>.</summary>
    public int IndexOf(PlaylistId id)
    {
        // Plejlisti je malo, pa je linearna pretraga dovoljna.
        for (var i = 0; i < Playlists.Length; i++)
        {
            if (Playlists[i].Id == id)
            {
                return i;
            }
        }

        return NotFoundIndex;
    }

    public bool TryGet(PlaylistId id, [NotNullWhen(true)] out Playlist? playlist)
    {
        var index = IndexOf(id);
        playlist = index == NotFoundIndex ? null : Playlists[index];
        return playlist is not null;
    }

    /// <summary>Sve plejliste u kojima se pesma nalazi, po redosledu skupa.</summary>
    public IEnumerable<Playlist> PlaylistsContaining(TrackId trackId) =>
        Playlists.Where(playlist => playlist.Contains(trackId));

    public PlaylistSet Add(Playlist playlist) => Insert(Count, playlist);

    public PlaylistSet Insert(int index, Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, Count);

        if (Contains(playlist.Id))
        {
            throw new ArgumentException($"Plejlista sa Id-jem {playlist.Id} je već u skupu.", nameof(playlist));
        }

        return new PlaylistSet(Playlists.Insert(index, playlist));
    }

    public PlaylistSet Remove(PlaylistId id)
    {
        var index = IndexOf(id);

        return index == NotFoundIndex ? this : new PlaylistSet(Playlists.RemoveAt(index));
    }

    /// <summary>Premešta plejlistu tako da posle izmene bude na poziciji <paramref name="toIndex"/>.</summary>
    public PlaylistSet Move(int fromIndex, int toIndex)
    {
        ValidateIndex(fromIndex);
        ValidateIndex(toIndex);

        if (fromIndex == toIndex)
        {
            return this;
        }

        var playlist = Playlists[fromIndex];
        return new PlaylistSet(Playlists.RemoveAt(fromIndex).Insert(toIndex, playlist));
    }

    /// <summary>Zamenjuje plejlistu sa istim Id-jem novom verzijom (posle izmene pesama ili imena).</summary>
    public PlaylistSet Replace(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        var index = IndexOf(playlist.Id);
        if (index == NotFoundIndex)
        {
            throw new ArgumentException($"Plejlista sa Id-jem {playlist.Id} nije u skupu.", nameof(playlist));
        }

        return ReferenceEquals(Playlists[index], playlist) ? this : new PlaylistSet(Playlists.SetItem(index, playlist));
    }

    private void ValidateIndex(int index, [CallerArgumentExpression(nameof(index))] string? paramName = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index, paramName);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count, paramName);
    }
}
