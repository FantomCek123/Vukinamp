using System.Collections.Immutable;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using VuknamP.Core.Media;
using VuknamP.Core.Tracks;
using VuknamP.UI.Skins;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>
/// Lista pesama koja crta samo vidljive redove (virtuelna): izbor mišem i tastaturom (Ctrl, Shift), pomeranje
/// točkićem i trakom, prevlačenje izabranih pesama na novo mesto. Koristi se za plejlistu i za queue. Ništa ne menja
/// sama: javlja šta korisnik traži (aktiviranje, brisanje, premeštanje), a pozivalac to prosleđuje plejeru.
/// </summary>
public sealed class TrackListView : Control
{
    private const int WheelRows = 3;
    private const int DragThresholdPixels = 4;
    private const int WheelDeltaUnit = 120;
    private const int CaretDashLength = 1;
    private const int DropMarkerHeight = 2;
    private const int NumberColumnPadding = 2;
    private const int DurationColumnWidth = 30;
    private const int TextInset = 2;

    private readonly ISkin _skin;
    private readonly ListSelection _selection = new();
    private readonly ListViewport _viewport = new(PlaylistWindowLayout.RowHeight);

    private ImmutableArray<Track> _items = ImmutableArray<Track>.Empty;
    private TrackId? _currentId;
    private IReadOnlyDictionary<TrackId, int> _queuePositions = new Dictionary<TrackId, int>();
    private Func<TrackId, int>? _indexOf;
    private bool _isFileDragOver;
    private string _emptyText = string.Empty;
    private int _zoom = 1;

    // Pritisnut red: izbor se menja tek na otpuštanje ako je to bio klik na već izabran red (može biti početak prevlačenja).
    private int _pressedRow = -1;
    private Point _pressPoint;
    private bool _isDragging;
    private int _dropIndex;
    private bool _isScrollDragging;
    private int _scrollGrabOffset;

    // Prevlačenje u drugu listu: izvor zna da je miš iznad partnera, a partner crta svoje mesto umetanja.
    private bool _isOverPartner;
    private int _externalDropIndex = -1;

    public TrackListView(ISkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);

        _skin = skin;
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw,
            true);
        TabStop = true;
        AllowDrop = true;
    }

    /// <summary>Dvoklik ili Enter na pesmi.</summary>
    public event EventHandler<TrackActivatedEventArgs>? ItemActivated;

    /// <summary>Taster Delete: ukloniti izabrane pesme.</summary>
    public event EventHandler? DeleteRequested;

    /// <summary>Izabrane pesme treba premestiti ispred pesme na zadatom mestu (prevlačenje ili Alt+strelice).</summary>
    public event EventHandler<TracksMoveEventArgs>? MoveRequested;

    /// <summary>Desni klik ili taster menija; tačka je na ekranu.</summary>
    public event EventHandler<ContextMenuRequestedEventArgs>? ContextMenuRequested;

    public event EventHandler? SelectionChanged;

    /// <summary>Fajlovi ili folderi prevučeni iz Explorera, sa mestom umetanja.</summary>
    public event EventHandler<FilesDroppedEventArgs>? FilesDropped;

    /// <summary>Izabrane pesme su prevučene u listu <see cref="DragPartner"/> (plejlista ↔ queue).</summary>
    public event EventHandler<TracksTransferEventArgs>? TransferRequested;

    /// <summary>Druga lista u koju se izabrane pesme mogu prevući (za plejlistu queue, za queue plejlista).</summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public TrackListView? DragPartner { get; set; }

    /// <summary>Uvećanje: broj piksela ekrana po pikselu skina.</summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Zoom
    {
        get => _zoom;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

            if (_zoom != value)
            {
                _zoom = value;
                Invalidate();
            }
        }
    }

    /// <summary>Poruka u praznoj listi.</summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string EmptyText
    {
        get => _emptyText;
        set
        {
            _emptyText = value ?? string.Empty;
            Invalidate();
        }
    }

    /// <summary>
    /// Da li se izabrane pesme mogu premeštati (prevlačenjem i Alt+strelicama). Isključeno dok je plejlista filtrirana:
    /// mesto u skraćenoj listi nije mesto u plejlisti.
    /// </summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool AllowReorder { get; set; } = true;

    public int ItemCount => _items.Length;

    public IReadOnlyList<Track> SelectedTracks => _selection.GetSelectedTracks();

    public IReadOnlyList<TrackId> SelectedIds => _selection.GetSelectedIds();

    public ImmutableArray<Track> Items => _items;

    /// <summary>Nov sadržaj; izbor i pomak ostaju koliko je moguće.</summary>
    public void SetItems(ImmutableArray<Track> items)
    {
        if (items == _items)
        {
            return;
        }

        var selectedBefore = _selection.SelectedCount;
        _items = items;
        _selection.SetItems(items);
        UpdateViewport();
        Invalidate();

        if (selectedBefore != _selection.SelectedCount)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Prikazuje drugu listu: izbor i pomak kreću ispočetka.</summary>
    public void ShowNewList(ImmutableArray<Track> items)
    {
        // Uvek ispočetka, i kad je nova lista prazna (prazna lista je ista kao ImmutableArray.Empty, pa SetItems ne bi
        // ništa uradio i ostao bi prikaz prethodne plejliste).
        _selection.Reset();
        _items = items;
        _selection.SetItems(items);
        _viewport.ScrollTo(0);
        UpdateViewport();
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Pomera listu tako da red bude prvi vidljiv (koliko dozvoljava kraj liste), npr. pesma koja je počela.</summary>
    public void ScrollToTop(int index)
    {
        if (index < 0 || index >= _items.Length)
        {
            return;
        }

        _viewport.ScrollTo(index);
        Invalidate();
    }

    /// <summary>Mesta pesama u queue-u (od 1), za oznaku "[n]" iza naziva, kao u Winampu.</summary>
    /// <summary>
    /// Stanje skidanja pesama koje se pre puštanja skidaju (YouTube): neskinute su bleđe, a dok se skidaju iza naziva
    /// stoji procenat. Null: bez oznaka.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public IMediaDownloadStatus? DownloadStatus { get; set; }

    public void SetQueuePositions(IReadOnlyDictionary<TrackId, int> positions)
    {
        ArgumentNullException.ThrowIfNull(positions);

        if (!ReferenceEquals(positions, _queuePositions))
        {
            _queuePositions = positions;
            Invalidate();
        }
    }

    /// <summary>
    /// Redni broj pesme u celoj plejlisti (od 0), kad lista prikazuje samo deo (filter); null znači da je broj mesto u
    /// listi.
    /// </summary>
    public void SetRowNumbers(Func<TrackId, int>? indexOf)
    {
        _indexOf = indexOf;
        Invalidate();
    }

    /// <summary>Mesto umetanja pesama koje se prevlače iz partnera; −1 kad miš nije iznad ove liste.</summary>
    public int ExternalDropIndex => _externalDropIndex;

    /// <summary>
    /// Pesme iz druge liste se prevlače preko ove: ako je <paramref name="screenPoint"/> iznad nje, crta se mesto
    /// umetanja (kraj liste kad premeštanje nije dozvoljeno) i vraća se tačno.
    /// </summary>
    public bool TrySetExternalDrop(Point screenPoint)
    {
        if (!Visible || !RectangleToScreen(ClientRectangle).Contains(screenPoint))
        {
            return false;
        }

        var y = ToSkinPoint(PointToClient(screenPoint)).Y - PlaylistWindowLayout.FrameThickness;
        var index = AllowReorder ? _viewport.InsertIndexAt(y) : _items.Length;
        if (index != _externalDropIndex)
        {
            _externalDropIndex = index;
            Invalidate();
        }

        return true;
    }

    /// <summary>Miš je napustio listu ili je prevlačenje gotovo.</summary>
    public void ClearExternalDrop()
    {
        if (_externalDropIndex >= 0)
        {
            _externalDropIndex = -1;
            Invalidate();
        }
    }

    /// <summary>Mesto pesme u prikazanoj listi; −1 kad je nema.</summary>
    public int IndexOf(TrackId id)
    {
        for (var i = 0; i < _items.Length; i++)
        {
            if (_items[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Pesma koja svira se crta isticanjem.</summary>
    public void SetCurrent(TrackId? id)
    {
        if (_currentId != id)
        {
            _currentId = id;
            Invalidate();
        }
    }

    public void SelectAll()
    {
        _selection.SelectAll();
        OnSelectionChanged();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateViewport();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        graphics.ScaleTransform(_zoom, _zoom);

        var style = _skin.List;
        var bounds = new Rectangle(Point.Empty, SkinSize);
        _skin.DrawListFrame(graphics, bounds);

        var content = GetContentBounds();
        var state = graphics.Save();
        graphics.SetClip(content);

        if (_items.IsEmpty)
        {
            _skin.DrawListText(graphics, _emptyText, content, style.Hint, ListTextAlignment.Center);
        }

        DrawRows(graphics, style, content);

        if ((_isDragging && !_isOverPartner && AllowReorder) || _isFileDragOver)
        {
            DrawDropMarker(graphics, style, content, _dropIndex);
        }
        else if (_externalDropIndex >= 0)
        {
            DrawDropMarker(graphics, style, content, _externalDropIndex);
        }

        graphics.Restore(state);

        if (_viewport.NeedsScrollBar)
        {
            var track = GetScrollTrack();
            _skin.DrawScrollBar(graphics, track, _viewport.GetThumb(track), _isScrollDragging);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDown(e);
        Focus();

        var point = ToSkinPoint(e.Location);
        if (_viewport.NeedsScrollBar && GetScrollTrack().Contains(point))
        {
            if (e.Button == MouseButtons.Left)
            {
                StartScrollDrag(point);
            }

            return;
        }

        var row = _viewport.RowAt(point.Y - PlaylistWindowLayout.FrameThickness);
        if (e.Button == MouseButtons.Right)
        {
            _selection.EnsureSelected(row);
            OnSelectionChanged();
            return;
        }

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        var ctrl = (ModifierKeys & Keys.Control) != 0;
        var shift = (ModifierKeys & Keys.Shift) != 0;
        if (row < 0)
        {
            if (!ctrl && !shift)
            {
                _selection.Clear();
                OnSelectionChanged();
            }

            return;
        }

        _pressedRow = row;
        _pressPoint = e.Location;
        _isDragging = false;
        Capture = true;

        // Klik na već izabran red bez dodatnih tastera čeka: može da počne prevlačenje svih izabranih.
        if (!ctrl && !shift && _selection.IsSelected(row))
        {
            return;
        }

        _selection.Click(row, ctrl, shift);
        OnSelectionChanged();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);

        if (_isScrollDragging)
        {
            DragScroll(ToSkinPoint(e.Location));
            return;
        }

        if (_pressedRow < 0)
        {
            return;
        }

        if (!_isDragging)
        {
            var moved = Math.Max(Math.Abs(e.X - _pressPoint.X), Math.Abs(e.Y - _pressPoint.Y));
            if (moved < DragThresholdPixels)
            {
                return;
            }

            if (!_selection.IsSelected(_pressedRow))
            {
                return;
            }

            _isDragging = true;
        }

        // Iznad druge liste (plejlista ↔ queue) mesto umetanja crta ona; ova lista se tada ne pomera.
        var isOverPartner = DragPartner is { } partner && partner.TrySetExternalDrop(PointToScreen(e.Location));
        if (!isOverPartner)
        {
            DragPartner?.ClearExternalDrop();
        }

        if (isOverPartner != _isOverPartner)
        {
            _isOverPartner = isOverPartner;
            Invalidate();
        }

        if (isOverPartner)
        {
            return;
        }

        // Pri vučenju iznad ili ispod liste, lista se pomera red po red.
        var y = ToSkinPoint(e.Location).Y - PlaylistWindowLayout.FrameThickness;
        if (y < 0)
        {
            _viewport.ScrollBy(-1);
        }
        else if (y >= _viewport.ViewportHeight)
        {
            _viewport.ScrollBy(1);
        }

        _dropIndex = _viewport.InsertIndexAt(y);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseUp(e);

        if (_isScrollDragging)
        {
            _isScrollDragging = false;
            Capture = false;
            Invalidate();
            return;
        }

        var row = _pressedRow;
        var wasDragging = _isDragging;
        var wasOverPartner = _isOverPartner;
        var partnerIndex = DragPartner?.ExternalDropIndex ?? -1;
        _pressedRow = -1;
        _isDragging = false;
        _isOverPartner = false;
        DragPartner?.ClearExternalDrop();
        Capture = false;

        if (e.Button != MouseButtons.Left || row < 0)
        {
            return;
        }

        if (wasDragging && wasOverPartner)
        {
            var tracks = _selection.GetSelectedTracks();
            if (tracks.Count > 0)
            {
                var target = DragPartner is { AllowReorder: true } ? partnerIndex : -1;
                TransferRequested?.Invoke(this, new TracksTransferEventArgs(tracks, target));
            }
        }
        else if (wasDragging && AllowReorder)
        {
            var ids = _selection.GetSelectedIds();
            if (ids.Count > 0)
            {
                MoveRequested?.Invoke(this, new TracksMoveEventArgs(ids, _dropIndex));
            }
        }
        else if (_selection.IsSelected(row) && _selection.SelectedCount > 1 && (ModifierKeys & (Keys.Control | Keys.Shift)) == 0)
        {
            // Obični klik na red iz višestrukog izbora: izbor se sužava na taj red.
            _selection.Click(row, ctrl: false, shift: false);
            OnSelectionChanged();
        }

        Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);

        if (!Capture && (_pressedRow >= 0 || _isScrollDragging))
        {
            _pressedRow = -1;
            _isDragging = false;
            _isScrollDragging = false;
            _isOverPartner = false;
            DragPartner?.ClearExternalDrop();
            Invalidate();
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDoubleClick(e);

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        var point = ToSkinPoint(e.Location);
        if (_viewport.NeedsScrollBar && GetScrollTrack().Contains(point))
        {
            return;
        }

        var row = _viewport.RowAt(point.Y - PlaylistWindowLayout.FrameThickness);
        if (row >= 0)
        {
            ItemActivated?.Invoke(this, new TrackActivatedEventArgs(_items[row]));
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseWheel(e);

        _viewport.ScrollBy(-Math.Sign(e.Delta) * Math.Max(1, Math.Abs(e.Delta) / WheelDeltaUnit) * WheelRows);
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (HandleKey(keyData))
        {
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseClick(e);

        if (e.Button == MouseButtons.Right)
        {
            ContextMenuRequested?.Invoke(this, new ContextMenuRequestedEventArgs(PointToScreen(e.Location)));
        }
    }

    private Size SkinSize => new(Math.Max(1, Width / _zoom), Math.Max(1, Height / _zoom));

    private Rectangle GetContentBounds()
    {
        var size = SkinSize;
        var scrollWidth = _viewport.NeedsScrollBar ? PlaylistWindowLayout.ScrollBarWidth : 0;
        return new Rectangle(
            PlaylistWindowLayout.FrameThickness,
            PlaylistWindowLayout.FrameThickness,
            Math.Max(0, size.Width - (2 * PlaylistWindowLayout.FrameThickness) - scrollWidth),
            Math.Max(0, size.Height - (2 * PlaylistWindowLayout.FrameThickness)));
    }

    private Rectangle GetScrollTrack()
    {
        var size = SkinSize;
        return new Rectangle(
            size.Width - PlaylistWindowLayout.FrameThickness - PlaylistWindowLayout.ScrollBarWidth,
            PlaylistWindowLayout.FrameThickness,
            PlaylistWindowLayout.ScrollBarWidth,
            Math.Max(0, size.Height - (2 * PlaylistWindowLayout.FrameThickness)));
    }

    private Point ToSkinPoint(Point client) => new(client.X / _zoom, client.Y / _zoom);

    private void UpdateViewport()
    {
        _viewport.Configure(_items.Length, Math.Max(0, SkinSize.Height - (2 * PlaylistWindowLayout.FrameThickness)));
    }

    private void OnSelectionChanged()
    {
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void DrawRows(Graphics graphics, ListStyle style, Rectangle content)
    {
        var last = Math.Min(_items.Length, _viewport.FirstRow + _viewport.DrawnRows);
        for (var i = _viewport.FirstRow; i < last; i++)
        {
            var track = _items[i];
            var row = _viewport.GetRowBounds(i, content.Width);
            row.Offset(content.X, content.Y);

            if (_selection.IsSelected(i))
            {
                using var brush = new SolidBrush(style.SelectedBackground);
                graphics.FillRectangle(brush, row);
            }

            var download = DownloadStatus?.GetState(track.Location) ?? MediaDownloadState.None;
            var color = track.Id == _currentId ? style.CurrentText
                : TrackRowText.IsDimmed(download) ? style.Hint
                : style.Text;
            var durationArea = new Rectangle(row.Right - DurationColumnWidth - TextInset, row.Y, DurationColumnWidth, row.Height);
            var labelArea = new Rectangle(
                row.X + TextInset,
                row.Y,
                Math.Max(0, row.Width - DurationColumnWidth - (2 * TextInset) - NumberColumnPadding),
                row.Height);

            var number = _indexOf?.Invoke(track.Id) ?? i;
            var label = TrackRowText.GetLabel(number >= 0 ? number : i, track);
            if (_queuePositions.TryGetValue(track.Id, out var queuePosition))
            {
                label = TrackRowText.AppendQueuePosition(label, queuePosition);
            }

            label = TrackRowText.AppendDownloadState(label, download);

            _skin.DrawListText(graphics, label, labelArea, color, ListTextAlignment.Left);
            _skin.DrawListText(graphics, TrackRowText.GetDuration(track), durationArea, color, ListTextAlignment.Right);

            if (i == _selection.CaretIndex && Focused)
            {
                using var pen = new Pen(style.Caret) { DashStyle = DashStyle.Dot };
                pen.DashPattern = [CaretDashLength, CaretDashLength];
                graphics.DrawRectangle(pen, row.X, row.Y, row.Width - 1, row.Height - 1);
            }
        }
    }

    protected override void OnDragOver(DragEventArgs drgevent)
    {
        ArgumentNullException.ThrowIfNull(drgevent);
        base.OnDragOver(drgevent);

        if (!DroppedFiles.HasFiles(drgevent.Data))
        {
            drgevent.Effect = DragDropEffects.None;
            return;
        }

        drgevent.Effect = DragDropEffects.Copy;
        var y = ToSkinPoint(PointToClient(new Point(drgevent.X, drgevent.Y))).Y - PlaylistWindowLayout.FrameThickness;
        if (y < PlaylistWindowLayout.RowHeight / 2)
        {
            _viewport.ScrollBy(-1);
        }
        else if (y >= _viewport.ViewportHeight - (PlaylistWindowLayout.RowHeight / 2))
        {
            _viewport.ScrollBy(1);
        }

        var dropIndex = _viewport.InsertIndexAt(y);
        if (!_isFileDragOver || dropIndex != _dropIndex)
        {
            _isFileDragOver = true;
            _dropIndex = dropIndex;
            Invalidate();
        }
    }

    protected override void OnDragLeave(EventArgs e)
    {
        base.OnDragLeave(e);
        _isFileDragOver = false;
        Invalidate();
    }

    protected override void OnDragDrop(DragEventArgs drgevent)
    {
        ArgumentNullException.ThrowIfNull(drgevent);
        base.OnDragDrop(drgevent);

        _isFileDragOver = false;
        Invalidate();

        var paths = DroppedFiles.GetPaths(drgevent.Data);
        if (paths.Count > 0)
        {
            FilesDropped?.Invoke(this, new FilesDroppedEventArgs(paths, _dropIndex));
        }
    }

    private void DrawDropMarker(Graphics graphics, ListStyle style, Rectangle content, int dropIndex)
    {
        var y = content.Y + ((dropIndex - _viewport.FirstRow) * PlaylistWindowLayout.RowHeight) - (DropMarkerHeight / 2);
        using var brush = new SolidBrush(style.DropMarker);
        graphics.FillRectangle(brush, content.X, y, content.Width, DropMarkerHeight);
    }

    private void StartScrollDrag(Point point)
    {
        var track = GetScrollTrack();
        if (_viewport.GetThumb(track) is { } thumb && thumb.Contains(point))
        {
            _scrollGrabOffset = point.Y - thumb.Y;
        }
        else
        {
            // Klik na traku van klizača pomera stranu.
            _viewport.ScrollBy(point.Y < (_viewport.GetThumb(track)?.Y ?? 0) ? -_viewport.FullRows : _viewport.FullRows);
            Invalidate();
            return;
        }

        _isScrollDragging = true;
        Capture = true;
        Invalidate();
    }

    private void DragScroll(Point point)
    {
        var track = GetScrollTrack();
        if (_viewport.GetThumb(track) is not { } thumb)
        {
            return;
        }

        _viewport.ScrollTo(_viewport.FirstRowFromThumbTop(track, thumb.Height, point.Y - _scrollGrabOffset));
        Invalidate();
    }

    private bool HandleKey(Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        var shift = (keyData & Keys.Shift) != 0;
        var ctrl = (keyData & Keys.Control) != 0;
        var alt = (keyData & Keys.Alt) != 0;

        if (_items.IsEmpty)
        {
            return false;
        }

        var caret = _selection.CaretIndex == ListSelection.NoIndex ? 0 : _selection.CaretIndex;

        if (alt && !ctrl && key is Keys.Up or Keys.Down)
        {
            MoveSelectedByOne(key == Keys.Up ? -1 : 1);
            return true;
        }

        if (alt || (ctrl && key != Keys.A && key != Keys.Home && key != Keys.End))
        {
            return false;
        }

        switch (key)
        {
            case Keys.Up:
                MoveCaretTo(caret - 1, shift);
                return true;
            case Keys.Down:
                MoveCaretTo(_selection.CaretIndex == ListSelection.NoIndex ? 0 : caret + 1, shift);
                return true;
            case Keys.PageUp:
                MoveCaretTo(caret - Math.Max(1, _viewport.FullRows - 1), shift);
                return true;
            case Keys.PageDown:
                MoveCaretTo(caret + Math.Max(1, _viewport.FullRows - 1), shift);
                return true;
            case Keys.Home:
                MoveCaretTo(0, shift);
                return true;
            case Keys.End:
                MoveCaretTo(_items.Length - 1, shift);
                return true;
            case Keys.A when ctrl:
                SelectAll();
                return true;
            case Keys.Enter when _selection.CaretIndex != ListSelection.NoIndex:
                ItemActivated?.Invoke(this, new TrackActivatedEventArgs(_items[_selection.CaretIndex]));
                return true;
            case Keys.Delete when _selection.SelectedCount > 0:
                DeleteRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case Keys.Apps:
                ContextMenuRequested?.Invoke(this, new ContextMenuRequestedEventArgs(PointToScreen(new Point(Width / 2, Height / 2))));
                return true;
            default:
                return false;
        }
    }

    private void MoveCaretTo(int index, bool extend)
    {
        _selection.MoveCaret(index, extend);
        _viewport.EnsureVisible(_selection.CaretIndex);
        OnSelectionChanged();
    }

    // Alt+gore ili dole: izabrane pesme se pomeraju za jedno mesto (ako je izbor jedan neprekinut blok ili više pesama).
    private void MoveSelectedByOne(int direction)
    {
        var ids = _selection.GetSelectedIds();
        if (ids.Count == 0 || !AllowReorder)
        {
            return;
        }

        var indices = Enumerable.Range(0, _items.Length).Where(_selection.IsSelected).ToArray();
        var insertIndex = direction < 0 ? indices[0] - 1 : indices[^1] + 2;
        if (insertIndex < 0 || insertIndex > _items.Length)
        {
            return;
        }

        MoveRequested?.Invoke(this, new TracksMoveEventArgs(ids, insertIndex));
    }
}
