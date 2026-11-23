using System.Collections.Immutable;
using VukinamP.Core.Tracks;

namespace VukinamP.Playback.History;

/// <summary>
/// Istorija puštenih pesama za Prev i Next, sa pozicijom trenutne pesme. Radi kao istorija u pregledaču:
/// Prev ide unazad, Next posle Prev prvo ide unapred kroz istoriju, a nova pesma briše deo istorije unapred.
/// Nepromenljiva je i deo je stanja sesije; svaka izmena vraća novu instancu.
/// </summary>
/// <remarks>
/// <para>
/// Ista pesma može da bude u istoriji više puta (npr. iz različitih ciklusa), ali ne dvaput zaredom:
/// ponovno puštanje trenutne pesme ne dodaje unos.
/// </para>
/// <para>
/// Pamti se najviše <see cref="Capacity"/> unosa; kad se pređe, briše se najstariji. Istorija ne zavisi od plejlisti:
/// pesma uklonjena iz plejliste ostaje u istoriji i Prev može da je pusti.
/// </para>
/// </remarks>
public sealed class PlaybackHistory
{
    /// <summary>Najviše unosa koji se pamte.</summary>
    public const int Capacity = 100;

    /// <summary>Pozicija prazne istorije.</summary>
    public const int NoPosition = -1;

    /// <summary>
    /// Pravi istoriju od sačuvanih unosa (od najstarijeg do najnovijeg) i pozicije trenutne pesme.
    /// Ako ima više od <see cref="Capacity"/> unosa, najstariji se odbacuju.
    /// </summary>
    /// <param name="entries">Unosi od najstarijeg do najnovijeg.</param>
    /// <param name="position">Indeks trenutne pesme; za praznu istoriju <see cref="NoPosition"/>.</param>
    public PlaybackHistory(IEnumerable<Track> entries, int position)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var items = new List<Track>();
        foreach (var track in entries)
        {
            if (track is null)
            {
                throw new ArgumentException("Istorija ne sme da sadrži null.", nameof(entries));
            }

            items.Add(track);
        }

        if (items.Count == 0)
        {
            if (position != NoPosition)
            {
                throw new ArgumentOutOfRangeException(nameof(position), position, "Prazna istorija nema poziciju.");
            }
        }
        else
        {
            ArgumentOutOfRangeException.ThrowIfNegative(position);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, items.Count);
        }

        var overflow = items.Count - Capacity;
        if (overflow > 0)
        {
            items.RemoveRange(0, overflow);
            position = Math.Max(0, position - overflow);
        }

        Entries = [.. items];
        Position = position;
    }

    // Za interne izmene: unosi i pozicija su već provereni.
    private PlaybackHistory(ImmutableArray<Track> entries, int position)
    {
        Entries = entries;
        Position = position;
    }

    public static PlaybackHistory Empty { get; } = new(ImmutableArray<Track>.Empty, NoPosition);

    /// <summary>Unosi od najstarijeg do najnovijeg.</summary>
    public ImmutableArray<Track> Entries { get; }

    /// <summary>Indeks trenutne pesme u <see cref="Entries"/>; <see cref="NoPosition"/> za praznu istoriju.</summary>
    public int Position { get; }

    public int Count => Entries.Length;

    public bool IsEmpty => Entries.IsEmpty;

    /// <summary>Trenutna (poslednja puštena ili tražena) pesma; null za praznu istoriju.</summary>
    public Track? Current => IsEmpty ? null : Entries[Position];

    /// <summary>True ako postoji pesma pre trenutne (Prev ima kuda).</summary>
    public bool CanGoBack => Position > 0;

    /// <summary>True ako je korisnik išao unazad, pa Next prvo ide unapred kroz istoriju.</summary>
    public bool CanGoForward => !IsEmpty && Position < Entries.Length - 1;

    /// <summary>
    /// Upisuje novu puštenu pesmu posle trenutne i postavlja je za trenutnu. Deo istorije unapred se briše.
    /// Ako je pesma ista kao trenutna, novi unos se ne dodaje (samo se osveže podaci pesme).
    /// </summary>
    public PlaybackHistory Record(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);

        if (!CanGoForward && Current == track)
        {
            return this;
        }

        var kept = CanGoForward ? Entries.RemoveRange(Position + 1, Entries.Length - Position - 1) : Entries;

        if (Current is { } current && current.Id == track.Id)
        {
            var refreshed = kept.SetItem(Position, track);
            return new PlaybackHistory(refreshed, Position);
        }

        var entries = kept.Add(track);
        if (entries.Length > Capacity)
        {
            entries = entries.RemoveAt(0);
        }

        return new PlaybackHistory(entries, entries.Length - 1);
    }

    /// <summary>Pomera poziciju na prethodnu pesmu (Prev).</summary>
    public PlaybackHistory MoveBack()
    {
        if (!CanGoBack)
        {
            throw new InvalidOperationException("Nema pesme pre trenutne.");
        }

        return new PlaybackHistory(Entries, Position - 1);
    }

    /// <summary>Pomera poziciju na sledeću pesmu u istoriji (Next posle Prev).</summary>
    public PlaybackHistory MoveForward()
    {
        if (!CanGoForward)
        {
            throw new InvalidOperationException("Nema pesme posle trenutne u istoriji.");
        }

        return new PlaybackHistory(Entries, Position + 1);
    }
}
