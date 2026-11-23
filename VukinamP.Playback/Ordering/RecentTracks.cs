using System.Collections.Immutable;
using VukinamP.Core.Tracks;

namespace VukinamP.Playback.Ordering;

/// <summary>
/// Nedavno odsvirane pesme iz svih plejlisti, od najstarije do najnovije, bez ponavljanja.
/// Služi za anti-repeat: pesma iz poslednjih N ne ide odmah na početak novog ciklusa.
/// Nepromenljiv je; svaka izmena vraća novu instancu.
/// </summary>
/// <remarks>
/// Čuva se uvek <see cref="Capacity"/> pesama, bez obzira na podešavanje, pa promena broja N u podešavanjima važi odmah.
/// </remarks>
public sealed class RecentTracks
{
    /// <summary>Najviše pesama koje se pamte; ujedno gornja granica podešavanja anti-repeat.</summary>
    public const int Capacity = 100;

    public const int NotFoundRank = -1;

    /// <summary>Pravi spisak od sačuvanih pesama (od najstarije do najnovije); za ponovljenu pesmu važi poslednje pojavljivanje.</summary>
    public RecentTracks(IEnumerable<TrackId> oldestToNewest)
    {
        ArgumentNullException.ThrowIfNull(oldestToNewest);

        var items = new List<TrackId>();
        foreach (var id in oldestToNewest)
        {
            if (id.IsEmpty)
            {
                throw new ArgumentException("Spisak nedavnih pesama ne sme da sadrži prazan TrackId.", nameof(oldestToNewest));
            }

            items.Remove(id);
            items.Add(id);
        }

        var overflow = items.Count - Capacity;
        if (overflow > 0)
        {
            items.RemoveRange(0, overflow);
        }

        Items = [.. items];
    }

    private RecentTracks(ImmutableArray<TrackId> items)
    {
        Items = items;
    }

    public static RecentTracks Empty { get; } = new(ImmutableArray<TrackId>.Empty);

    /// <summary>Pesme od najstarije do najnovije.</summary>
    public ImmutableArray<TrackId> Items { get; }

    public int Count => Items.Length;

    /// <summary>Dodaje pesmu kao najnoviju; ako je već u spisku, samo se pomera na kraj.</summary>
    public RecentTracks Add(TrackId trackId)
    {
        if (trackId.IsEmpty)
        {
            throw new ArgumentException("TrackId ne može biti prazan.", nameof(trackId));
        }

        if (!Items.IsEmpty && Items[^1] == trackId)
        {
            return this;
        }

        var items = Items.Remove(trackId).Add(trackId);
        if (items.Length > Capacity)
        {
            items = items.RemoveAt(0);
        }

        return new RecentTracks(items);
    }

    /// <summary>Koliko je pesama odsvirano posle ove: 0 za najnoviju, <see cref="NotFoundRank"/> ako je nema u spisku.</summary>
    public int RecencyRank(TrackId trackId)
    {
        var index = Items.IndexOf(trackId);
        return index < 0 ? NotFoundRank : Items.Length - 1 - index;
    }

    /// <summary>True ako je pesma među <paramref name="count"/> najnovijih.</summary>
    public bool IsAmongLast(TrackId trackId, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var rank = RecencyRank(trackId);
        return rank != NotFoundRank && rank < count;
    }

    /// <summary>Skup <paramref name="count"/> najnovijih pesama (ili svih, ako ih ima manje).</summary>
    public IReadOnlySet<TrackId> Last(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var take = Math.Min(count, Items.Length);
        var result = new HashSet<TrackId>(take);
        for (var i = Items.Length - take; i < Items.Length; i++)
        {
            result.Add(Items[i]);
        }

        return result;
    }
}
