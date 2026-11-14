using static VuknamP.UI.SearchWindow.SearchNativeMethods;

namespace VuknamP.UI.SearchWindow;

/// <summary>
/// Lista rezultata: Windows lista u virtuelnom režimu (traži samo redove koji se vide, pa i stotine hiljada
/// rezultata rade odmah), sa izgledom kao u Exploreru, strelicom redosleda u zaglavlju i izborom svega jednom porukom.
/// </summary>
internal sealed class SearchResultList : ListView
{
    private const string ExplorerTheme = "Explorer";
    private const nint AllItems = -1;

    private int _sortColumn = -1;
    private bool _isDescending;

    public SearchResultList()
    {
        View = View.Details;
        VirtualMode = true;
        FullRowSelect = true;
        HideSelection = false;
        MultiSelect = true;
        HeaderStyle = ColumnHeaderStyle.Clickable;
        BorderStyle = BorderStyle.None;
        ShowItemToolTips = true;
        UseCompatibleStateImageBehavior = false;
        DoubleBuffered = true;
    }

    /// <summary>Strelica u zaglavlju kolone po kojoj su rezultati poređani.</summary>
    public void SetSortIndicator(int column, bool descending)
    {
        _sortColumn = column;
        _isDescending = descending;
        ApplySortIndicator();
    }

    /// <summary>Bira sve redove (i one koji se ne vide), jednom porukom.</summary>
    public void SelectAllItems()
    {
        if (!IsHandleCreated || VirtualListSize == 0)
        {
            return;
        }

        var item = new ListItem { State = LvisSelected, StateMask = LvisSelected };
        SendMessageW(Handle, LvmSetItemState, AllItems, ref item);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Bez teme (stariji sistem) lista samo izgleda klasično.
        _ = SetWindowTheme(Handle, ExplorerTheme, null);
        ApplySortIndicator();
    }

    private void ApplySortIndicator()
    {
        if (!IsHandleCreated)
        {
            return;
        }

        var header = SendMessageW(Handle, LvmGetHeader, 0, 0);
        if (header == 0)
        {
            return;
        }

        for (var i = 0; i < Columns.Count; i++)
        {
            var item = new HeaderItem { Mask = HdiFormat };
            if (SendMessageW(header, HdmGetItemW, i, ref item) == 0)
            {
                continue;
            }

            item.Format &= ~(HdfSortUp | HdfSortDown);
            if (i == _sortColumn)
            {
                item.Format |= _isDescending ? HdfSortDown : HdfSortUp;
            }

            SendMessageW(header, HdmSetItemW, i, ref item);
        }
    }
}
