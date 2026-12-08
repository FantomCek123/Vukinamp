using static VukinamP.UI.SearchWindow.SearchNativeMethods;

namespace VukinamP.UI.SearchWindow;

/// <summary>
/// Lista rezultata: Windows lista u virtuelnom režimu (traži samo redove koji se vide, pa i stotine hiljada
/// rezultata rade odmah), sa izgledom kao u Exploreru, strelicom redosleda u zaglavlju i izborom svega jednom porukom.
/// </summary>
internal sealed class SearchResultList : ListView
{
    private const string ExplorerTheme = "Explorer";
    private const nint AllItems = -1;
    private const int WmPaint = 0x000F;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmCaptureChanged = 0x0215;
    private const long LowWordMask = 0xFFFF;
    private const int HighWordShift = 16;

    private int _sortColumn = -1;
    private bool _isDescending;

    // Biranje redova mišem: red pritisnut tasterom, da li je mogao da počne izbor, sidro i red pod mišem.
    private int _pressIndex = -1;
    private int _pressX;
    private bool _canSweep;
    private int _sweepAnchor = -1;
    private int _sweepCurrent = -1;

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

    /// <summary>
    /// Posle svakog crtanja liste (i delimičnog): prozor ovde crta okvire oko sadržaja otvorenih foldera, preko
    /// redova koje je nacrtao Windows. Druga vrednost je gornja ivica prvog reda (ispod zaglavlja).
    /// </summary>
    public event EventHandler<PaintEventArgs>? OverlayPaint;

    /// <summary>Gornja ivica prostora za redove (ispod zaglavlja kolona), u pikselima liste.</summary>
    public int RowsTop
    {
        get
        {
            var header = IsHandleCreated ? SendMessageW(Handle, LvmGetHeader, 0, 0) : 0;
            return header != 0 && GetWindowRect(header, out var bounds) ? bounds.Bottom - bounds.Top : 0;
        }
    }

    /// <summary>Miš je, birajući redove, izašao iz prozora: izabrano treba prevući (taster miša je još pritisnut).</summary>
    public event EventHandler? SweepLeftWindow;

    /// <summary>Da li se redovi upravo biraju vučenjem miša.</summary>
    public bool IsSweeping => _sweepAnchor >= 0;

    /// <summary>
    /// Iz <see cref="ListView.ItemDrag"/>: ako je vučenje počelo na redu koji nije bio izabran (bez Ctrl i Shift),
    /// počinje biranje redova mišem i vraća se true; inače (vuče se postojeći izbor) false, pa se izbor odmah prevlači.
    /// </summary>
    public bool TryStartSweep()
    {
        if (!_canSweep || _pressIndex < 0)
        {
            return false;
        }

        _sweepAnchor = _pressIndex;
        _sweepCurrent = _pressIndex;
        return true;
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WmLButtonDown:
                var press = PointFromLParam(m.LParam);
                _pressX = press.X;
                _pressIndex = ItemIndexAt(press);
                _canSweep = _pressIndex >= 0 && ModifierKeys == Keys.None && !IsItemSelected(_pressIndex);
                _sweepAnchor = -1;

                // Windows ovde čeka da li će miš početi da vuče; tada stiže ItemDrag (pa TryStartSweep).
                base.WndProc(ref m);
                _canSweep = false;
                if (IsSweeping)
                {
                    if ((MouseButtons & MouseButtons.Left) != 0)
                    {
                        Capture = true;
                    }
                    else
                    {
                        _sweepAnchor = -1;
                    }
                }

                return;

            case WmMouseMove when IsSweeping:
                ContinueSweep(PointFromLParam(m.LParam));
                return;

            case WmLButtonUp when IsSweeping:
                _sweepAnchor = -1;
                Capture = false;
                break;

            case WmCaptureChanged when IsSweeping:
                _sweepAnchor = -1;
                break;
        }

        base.WndProc(ref m);
        if (m.Msg == WmPaint && OverlayPaint is { } paint && IsHandleCreated)
        {
            using var graphics = CreateGraphics();
            paint(this, new PaintEventArgs(graphics, ClientRectangle));
        }
    }

    private static Point PointFromLParam(nint lParam)
    {
        var value = (long)lParam;
        return new Point(unchecked((short)(value & LowWordMask)), unchecked((short)((value >> HighWordShift) & LowWordMask)));
    }

    // Red pod tačkom u bilo kojoj koloni; −1 kad tu nema reda.
    private int ItemIndexAt(Point point)
    {
        if (!IsHandleCreated)
        {
            return -1;
        }

        var info = new HitTestInfo { X = point.X, Y = point.Y };
        return (int)SendMessageW(Handle, LvmSubItemHitTest, 0, ref info);
    }

    private bool IsItemSelected(int index) =>
        (SendMessageW(Handle, LvmGetItemState, index, (nint)LvisSelected) & (nint)LvisSelected) != 0;

    private void ContinueSweep(Point point)
    {
        // U stranu ili van liste: izabrano se prevlači (Windows preuzima miš za prevlačenje).
        if (SearchSweep.StartsDrag(point, _pressX, LogicalToDeviceUnits(SearchSweep.SidewaysLimit), RowsTop, ClientSize))
        {
            _sweepAnchor = -1;
            Capture = false;
            SweepLeftWindow?.Invoke(this, EventArgs.Empty);
            return;
        }

        var target = SearchSweep.GetTargetIndex(ItemIndexAt(point), VirtualListSize);
        if (target < 0 || target == _sweepCurrent)
        {
            return;
        }

        _sweepCurrent = target;
        SelectRange(_sweepAnchor, target);
    }

    // Izbor je tačno opseg od prvog reda do reda pod mišem; red pod mišem dobija fokus, prvi ostaje sidro za Shift+klik.
    private void SelectRange(int anchor, int target)
    {
        var none = new ListItem { State = 0, StateMask = LvisSelected };
        SendMessageW(Handle, LvmSetItemState, AllItems, ref none);

        var (first, last) = SearchSweep.GetRange(anchor, target);
        for (var index = first; index <= last; index++)
        {
            var selected = new ListItem { State = LvisSelected, StateMask = LvisSelected };
            SendMessageW(Handle, LvmSetItemState, index, ref selected);
        }

        var focused = new ListItem { State = LvisFocused, StateMask = LvisFocused };
        SendMessageW(Handle, LvmSetItemState, target, ref focused);
        SendMessageW(Handle, LvmSetSelectionMark, 0, anchor);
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

    /// <summary>Bira samo zadate opsege redova (ostali gube izbor); red sa fokusom ostaje isti.</summary>
    public void SelectOnly(IReadOnlyList<(int First, int Last)> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        if (!IsHandleCreated || VirtualListSize == 0)
        {
            return;
        }

        var none = new ListItem { State = 0, StateMask = LvisSelected };
        SendMessageW(Handle, LvmSetItemState, AllItems, ref none);

        foreach (var (first, last) in ranges)
        {
            for (var index = Math.Max(first, 0); index <= Math.Min(last, VirtualListSize - 1); index++)
            {
                var selected = new ListItem { State = LvisSelected, StateMask = LvisSelected };
                SendMessageW(Handle, LvmSetItemState, index, ref selected);
            }
        }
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
