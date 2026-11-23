using System.Diagnostics.CodeAnalysis;

namespace VukinamP.UI.SearchWindow;

/// <summary>
/// Delovi (stranice) rezultata koje je lista već dobila, i oni koji su traženi a još nisu stigli. Lista je virtuelna:
/// traži samo stranice koje se vide, a najstarije stranice preko granice se zaboravljaju, pa memorija ne raste ni kad
/// se prođe kroz stotine hiljada rezultata.
/// </summary>
public sealed class SearchPageCache<T>
    where T : class
{
    private readonly Dictionary<int, T[]> _pages = [];
    private readonly Queue<int> _order = new();
    private readonly HashSet<int> _pending = [];
    private readonly int _maxPages;

    public SearchPageCache(int pageSize, int maxPages)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPages, 1);

        PageSize = pageSize;
        _maxPages = maxPages;
    }

    public int PageSize { get; }

    /// <summary>Broj zapamćenih stranica.</summary>
    public int Count => _pages.Count;

    public int GetPage(int index) => index / PageSize;

    public bool TryGet(int index, [NotNullWhen(true)] out T? item)
    {
        item = null;
        if (index < 0 || !_pages.TryGetValue(GetPage(index), out var page))
        {
            return false;
        }

        var position = index - (GetPage(index) * PageSize);
        if (position >= page.Length)
        {
            return false;
        }

        item = page[position];
        return true;
    }

    /// <summary>Da li stranicu treba tražiti (nije zapamćena i nije već tražena).</summary>
    public bool NeedsRequest(int page) => page >= 0 && !_pages.ContainsKey(page) && !_pending.Contains(page);

    public void MarkPending(int page) => _pending.Add(page);

    /// <summary>Stranica je stigla; najstarija stranica preko granice se zaboravlja.</summary>
    public void Store(int page, IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        _pending.Remove(page);
        if (!_pages.ContainsKey(page))
        {
            _order.Enqueue(page);
        }

        _pages[page] = [.. items];
        while (_pages.Count > _maxPages && _order.TryDequeue(out var oldest))
        {
            if (oldest != page)
            {
                _pages.Remove(oldest);
            }
            else
            {
                _order.Enqueue(oldest);
            }
        }
    }

    /// <summary>Tražena stranica nije stigla (prekid, greška); može da se traži ponovo.</summary>
    public void Forget(int page) => _pending.Remove(page);

    public void Clear()
    {
        _pages.Clear();
        _order.Clear();
        _pending.Clear();
    }
}
