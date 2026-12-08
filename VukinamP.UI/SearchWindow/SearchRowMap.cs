using VukinamP.Sources.FileSearch;

namespace VukinamP.UI.SearchWindow;

/// <summary>
/// Redovi liste pretrage kad su neki folderi otvoreni na mestu: osnovni rezultati (virtuelni, traže se deo po deo) i,
/// odmah ispod otvorenog foldera, njegov sadržaj (uvučen; i podfolder u njemu može da se otvori). Preslikava red
/// liste na osnovni rezultat ili na stavku iz otvorenog foldera, i daje grupe redova za okvir oko sadržaja.
/// </summary>
public sealed class SearchRowMap
{
    // Otvoreni folderi iz osnovnih rezultata, po mestu u osnovnim rezultatima.
    private readonly SortedDictionary<int, List<SearchChildRow>> _expansions = [];

    /// <summary>Broj redova iz otvorenih foldera (svi nivoi).</summary>
    public int ChildCount { get; private set; }

    /// <summary>Da li je neki folder otvoren.</summary>
    public bool HasExpansions => _expansions.Count > 0;

    /// <summary>Ukupno redova u listi za <paramref name="baseCount"/> osnovnih rezultata.</summary>
    public int GetDisplayCount(int baseCount) => baseCount + ChildCount;

    /// <summary>Šta je u redu liste: osnovni rezultat (<see cref="SearchRow.BaseIndex"/>) ili stavka otvorenog foldera.</summary>
    public SearchRow Resolve(int displayIndex)
    {
        var offset = 0;
        foreach (var (baseIndex, rows) in _expansions)
        {
            var anchor = baseIndex + offset;
            if (displayIndex <= anchor)
            {
                return new SearchRow(displayIndex - offset, null, displayIndex == anchor ? baseIndex : -1);
            }

            if (displayIndex <= anchor + rows.Count)
            {
                return new SearchRow(-1, rows[displayIndex - anchor - 1], baseIndex);
            }

            offset += rows.Count;
        }

        return new SearchRow(displayIndex - offset, null, -1);
    }

    /// <summary>Red liste osnovnog rezultata <paramref name="baseIndex"/>.</summary>
    public int ToDisplayIndex(int baseIndex)
    {
        var offset = 0;
        foreach (var (anchor, rows) in _expansions)
        {
            if (anchor >= baseIndex)
            {
                break;
            }

            offset += rows.Count;
        }

        return baseIndex + offset;
    }

    public bool IsExpanded(int baseIndex) => _expansions.ContainsKey(baseIndex);

    /// <summary>Otvara osnovni rezultat (folder) sa sadržajem <paramref name="children"/>.</summary>
    public void Expand(int baseIndex, IReadOnlyList<FileSearchItem> children)
    {
        ArgumentNullException.ThrowIfNull(children);

        Collapse(baseIndex);
        var rows = children.Select(item => new SearchChildRow(item, 1)).ToList();
        _expansions[baseIndex] = rows;
        ChildCount += rows.Count;
    }

    public void Collapse(int baseIndex)
    {
        if (_expansions.Remove(baseIndex, out var rows))
        {
            ChildCount -= rows.Count;
        }
    }

    /// <summary>Otvara podfolder unutar otvorenog foldera: sadržaj ide odmah ispod njega, uvučen jedan nivo više.</summary>
    public void Expand(SearchChildRow row, IReadOnlyList<FileSearchItem> children)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(children);

        if (!TryFind(row, out var rows, out var index))
        {
            return;
        }

        Collapse(row);
        rows.InsertRange(index + 1, children.Select(item => new SearchChildRow(item, row.Depth + 1)));
        ChildCount += children.Count;
        row.IsExpanded = true;
    }

    /// <summary>Zatvara podfolder: uklanjaju se svi redovi ispod njega koji su dublje uvučeni.</summary>
    public void Collapse(SearchChildRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (!TryFind(row, out var rows, out var index))
        {
            return;
        }

        var end = index + 1;
        while (end < rows.Count && rows[end].Depth > row.Depth)
        {
            end++;
        }

        var removed = end - index - 1;
        rows.RemoveRange(index + 1, removed);
        ChildCount -= removed;
        row.IsExpanded = false;
    }

    public void Clear()
    {
        _expansions.Clear();
        ChildCount = 0;
    }

    /// <summary>
    /// Redovi foldera "u kome je fokus" (Ctrl+A): za otvoren folder njegov sadržaj, za stavku iz otvorenog foldera
    /// sve stavke iz istog foldera (fajlovi i folderi direktno u njemu; sadržaj otvorenih podfoldera ne). Opsezi
    /// redova liste, poređani; null kad red nije ni otvoren folder ni u otvorenom folderu (tada se bira sve).
    /// </summary>
    public IReadOnlyList<(int First, int Last)>? GetFolderScope(int displayIndex)
    {
        var row = Resolve(displayIndex);
        if (row.AnchorIndex < 0 || !_expansions.TryGetValue(row.AnchorIndex, out var rows))
        {
            return null;
        }

        var firstChild = ToDisplayIndex(row.AnchorIndex) + 1;
        if (row.Child is not { } child)
        {
            return CollectRanges(rows, firstChild, 0, rows.Count, depth: 1);
        }

        var index = rows.IndexOf(child);
        if (index < 0)
        {
            return null;
        }

        if (child.IsExpanded)
        {
            var end = index + 1;
            while (end < rows.Count && rows[end].Depth > child.Depth)
            {
                end++;
            }

            return CollectRanges(rows, firstChild, index + 1, end, child.Depth + 1);
        }

        var start = index;
        while (start > 0 && rows[start - 1].Depth >= child.Depth)
        {
            start--;
        }

        var stop = index + 1;
        while (stop < rows.Count && rows[stop].Depth >= child.Depth)
        {
            stop++;
        }

        return CollectRanges(rows, firstChild, start, stop, child.Depth);
    }

    // Uzastopni redovi nivoa depth između start i end (bez kraja), kao opsezi redova liste.
    private static List<(int First, int Last)> CollectRanges(List<SearchChildRow> rows, int firstChild, int start, int end, int depth)
    {
        var ranges = new List<(int First, int Last)>();
        var rangeStart = -1;
        for (var i = start; i <= end; i++)
        {
            var inScope = i < end && rows[i].Depth == depth;
            if (inScope && rangeStart < 0)
            {
                rangeStart = i;
            }
            else if (!inScope && rangeStart >= 0)
            {
                ranges.Add((firstChild + rangeStart, firstChild + i - 1));
                rangeStart = -1;
            }
        }

        return ranges;
    }

    /// <summary>Grupe za okvir: red otvorenog foldera i poslednji red njegovog sadržaja (redovi liste).</summary>
    public IReadOnlyList<(int First, int Last)> GetGroups()
    {
        var groups = new List<(int First, int Last)>(_expansions.Count);
        var offset = 0;
        foreach (var (baseIndex, rows) in _expansions)
        {
            var first = baseIndex + offset;
            groups.Add((first, first + rows.Count));
            offset += rows.Count;
        }

        return groups;
    }

    private bool TryFind(SearchChildRow row, out List<SearchChildRow> rows, out int index)
    {
        foreach (var candidate in _expansions.Values)
        {
            index = candidate.IndexOf(row);
            if (index >= 0)
            {
                rows = candidate;
                return true;
            }
        }

        rows = [];
        index = -1;
        return false;
    }
}
