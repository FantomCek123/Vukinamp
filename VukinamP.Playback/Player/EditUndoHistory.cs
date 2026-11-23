using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;

namespace VukinamP.Playback.Player;

/// <summary>
/// Prethodna stanja plejlisti i queue-a za Ctrl+Z (odluka korisnika: samo nekoliko koraka unazad i samo plejliste i
/// queue, ništa drugo). Izmene koje stignu jedna za drugom u kratkom roku (npr. dodavanje pa premeštanje, ili više
/// pesama u queue odjednom) su jedan korak, pa jedan Ctrl+Z vraća celu radnju. Nije bezbedna za više niti: koristi
/// je samo nit kontrolera.
/// </summary>
public sealed class EditUndoHistory
{
    /// <summary>Koliko koraka se pamti.</summary>
    public const int DefaultCapacity = 10;

    /// <summary>Izmene bliže od ovoga su jedan korak.</summary>
    public static readonly TimeSpan DefaultGroupWindow = TimeSpan.FromMilliseconds(500);

    private readonly LinkedList<EditUndoState> _states = new();
    private readonly int _capacity;
    private readonly TimeSpan _groupWindow;
    private TimeSpan? _lastEdit;

    public EditUndoHistory(int capacity = DefaultCapacity, TimeSpan? groupWindow = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _capacity = capacity;
        _groupWindow = groupWindow ?? DefaultGroupWindow;
    }

    public bool CanUndo => _states.Count > 0;

    public int Count => _states.Count;

    /// <summary>
    /// Pamti stanje pre izmene napravljene u trenutku <paramref name="now"/> (monotono vreme). Izmena u roku od
    /// prethodne ne dodaje nov korak: ostaje stanje pre prve izmene u nizu. Najstariji korak preko granice se briše.
    /// </summary>
    public void Record(EditUndoState before, TimeSpan now)
    {
        ArgumentNullException.ThrowIfNull(before);

        var isGrouped = _lastEdit is { } last && now - last < _groupWindow && _states.Count > 0;
        _lastEdit = now;
        if (isGrouped)
        {
            return;
        }

        _states.AddLast(before);
        if (_states.Count > _capacity)
        {
            _states.RemoveFirst();
        }
    }

    /// <summary>Poslednje zapamćeno stanje (i briše ga iz istorije).</summary>
    public bool TryUndo(out EditUndoState? state)
    {
        _lastEdit = null;
        if (_states.Last is not { } last)
        {
            state = null;
            return false;
        }

        _states.RemoveLast();
        state = last.Value;
        return true;
    }
}

/// <summary>Plejliste i queue u jednom trenutku (nepromenljivi, pa se samo pamte reference).</summary>
public sealed record EditUndoState(PlaylistSet Playlists, PlayQueue Queue);
