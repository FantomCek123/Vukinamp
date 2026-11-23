using System.Collections.Immutable;
using VukinamP.Core.Tracks;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Izbor redova u listi pesama (jedan klik, Ctrl, Shift, tastatura). Pamti se po <see cref="TrackId"/>, a ne po
/// poziciji, pa izbor preživi izmenu liste (dodavanje, premeštanje) dok pesme koje su izabrane postoje.
/// </summary>
public sealed class ListSelection
{
    public const int NoIndex = -1;

    private readonly HashSet<TrackId> _selected = [];
    private Dictionary<TrackId, int> _indexById = [];
    private ImmutableArray<Track> _items = ImmutableArray<Track>.Empty;
    private TrackId? _caret;
    private TrackId? _anchor;

    public int Count => _items.Length;

    public int SelectedCount => _selected.Count;

    /// <summary>Red sa kog kreće kretanje tastaturom; <see cref="NoIndex"/> kad ga nema.</summary>
    public int CaretIndex => IndexOf(_caret);

    public bool IsSelected(int index) => index >= 0 && index < _items.Length && _selected.Contains(_items[index].Id);

    public IReadOnlyList<Track> GetSelectedTracks() => [.. _items.Where(track => _selected.Contains(track.Id))];

    public IReadOnlyList<TrackId> GetSelectedIds() => [.. _items.Where(track => _selected.Contains(track.Id)).Select(track => track.Id)];

    /// <summary>
    /// Nov sadržaj liste. Izbor se zadržava za pesme koje su ostale; ako je sve izabrano nestalo (pesme su uklonjene),
    /// bira se pesma na mestu gde je bio kursor, pa se uzastopno brisanje nastavlja bez ponovnog biranja.
    /// </summary>
    public void SetItems(ImmutableArray<Track> items)
    {
        if (items == _items)
        {
            return;
        }

        var previousCaret = CaretIndex;
        var hadSelection = _selected.Count > 0;

        _items = items;
        _indexById = new Dictionary<TrackId, int>(items.Length);
        for (var i = 0; i < items.Length; i++)
        {
            _indexById.TryAdd(items[i].Id, i);
        }

        _selected.RemoveWhere(id => !_indexById.ContainsKey(id));
        if (_caret is { } caret && !_indexById.ContainsKey(caret))
        {
            _caret = null;
        }

        if (_anchor is { } anchor && !_indexById.ContainsKey(anchor))
        {
            _anchor = null;
        }

        if (hadSelection && _selected.Count == 0 && items.Length > 0 && previousCaret != NoIndex)
        {
            SelectOnly(Math.Min(previousCaret, items.Length - 1));
        }
    }

    /// <summary>Briše izbor i kursor (npr. kad se prikaže druga lista).</summary>
    public void Reset()
    {
        _selected.Clear();
        _caret = null;
        _anchor = null;
    }

    /// <summary>Klik mišem: obično bira samo taj red, Ctrl ga dodaje ili skida, Shift bira raspon od sidra.</summary>
    public void Click(int index, bool ctrl, bool shift)
    {
        if (index < 0 || index >= _items.Length)
        {
            return;
        }

        if (shift)
        {
            SelectRange(index, keepExisting: ctrl);
        }
        else if (ctrl)
        {
            var id = _items[index].Id;
            if (!_selected.Remove(id))
            {
                _selected.Add(id);
            }

            _caret = id;
            _anchor = id;
        }
        else
        {
            SelectOnly(index);
        }
    }

    /// <summary>Kretanje tastaturom na red <paramref name="index"/> (ograničen na listu); sa <paramref name="extend"/> širi izbor.</summary>
    public void MoveCaret(int index, bool extend)
    {
        if (_items.IsEmpty)
        {
            return;
        }

        var target = Math.Clamp(index, 0, _items.Length - 1);
        if (extend)
        {
            SelectRange(target, keepExisting: false);
        }
        else
        {
            SelectOnly(target);
        }
    }

    /// <summary>Desni klik: red ispod miša se bira samo ako već nije izabran, da meni radi nad celim izborom.</summary>
    public void EnsureSelected(int index)
    {
        if (index >= 0 && index < _items.Length && !IsSelected(index))
        {
            SelectOnly(index);
        }
    }

    public void SelectAll()
    {
        foreach (var track in _items)
        {
            _selected.Add(track.Id);
        }

        if (_caret is null && !_items.IsEmpty)
        {
            _caret = _items[0].Id;
            _anchor = _caret;
        }
    }

    /// <summary>Skida izbor, kursor ostaje.</summary>
    public void Clear() => _selected.Clear();

    private int IndexOf(TrackId? id) => id is { } value && _indexById.TryGetValue(value, out var index) ? index : NoIndex;

    private void SelectOnly(int index)
    {
        _selected.Clear();
        var id = _items[index].Id;
        _selected.Add(id);
        _caret = id;
        _anchor = id;
    }

    // Raspon ide od sidra do reda; bez sidra, od kursora, a bez njega samo taj red. Sidro ostaje gde je bilo.
    private void SelectRange(int index, bool keepExisting)
    {
        var anchorIndex = IndexOf(_anchor);
        if (anchorIndex == NoIndex)
        {
            anchorIndex = CaretIndex == NoIndex ? index : CaretIndex;
            _anchor = _items[anchorIndex].Id;
        }

        if (!keepExisting)
        {
            _selected.Clear();
        }

        for (var i = Math.Min(anchorIndex, index); i <= Math.Max(anchorIndex, index); i++)
        {
            _selected.Add(_items[i].Id);
        }

        _caret = _items[index].Id;
    }
}
