using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using VukinamP.Core.Playlists;
using VukinamP.UI.Skins;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Traka sa karticama plejlisti, po redosledu tranzicije, dugmetom "+" za novu i kockicom tranzicije skroz desno
/// (svetli dok je tranzicija uključena; klik je uključuje ili isključuje). Klik bira plejlistu, prevlačenje
/// kartice menja redosled, dvoklik traži preimenovanje, desni klik meni, točkić pomera traku kad kartice ne staju.
/// Fajlovi prevučeni na karticu dodaju se u tu plejlistu.
/// </summary>
public sealed class PlaylistTabStrip : Control
{
    private const int WheelStep = 30;
    private const int WheelDeltaUnit = 120;
    private const int DragThresholdPixels = 4;
    private const int DropMarkerWidth = 2;
    private const string TabToolTip = "Click to show, drag to reorder (transition order), double-click to rename, right-click for menu";
    private const string TransitionOnToolTip = "Transition: on (the playlists take turns over time). Click to turn it off.";
    private const string TransitionOffToolTip = "Transition: off (the next track comes from the open playlist). Click to turn it on.";

    private readonly ISkin _skin;
    private readonly Bitmap _measureBitmap = new(1, 1);
    private readonly Graphics _measureGraphics;
    private readonly HoverToolTip _toolTip;

    private IReadOnlyList<PlaylistTab> _tabs = [];
    private List<int> _widths = [];
    private PlaylistId? _selected;
    private int _offset;
    private bool _isAddPressed;
    private bool _isTogglePressed;
    private bool _isTransitionOn = true;
    private int _zoom = 1;

    // Prevlačenje kartice: koja je pritisnuta, gde, da li je prevlačenje počelo i gde bi pala.
    private int _pressedTab = -1;
    private Point _pressPoint;
    private bool _isDragging;
    private int _dropIndex;

    public PlaylistTabStrip(ISkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);

        _skin = skin;
        _measureGraphics = Graphics.FromImage(_measureBitmap);
        _measureGraphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        _toolTip = new HoverToolTip(this);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        AllowDrop = true;
    }

    public event EventHandler<PlaylistId>? TabSelected;

    public event EventHandler? AddRequested;

    /// <summary>Klik na kockicu tranzicije (uključi ako je isključena, isključi ako je uključena).</summary>
    public event EventHandler? TransitionToggleRequested;

    /// <summary>Kockica tranzicije svetli (tranzicija uključena i nije stigla do kraja).</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsTransitionOn
    {
        get => _isTransitionOn;
        set
        {
            if (_isTransitionOn != value)
            {
                _isTransitionOn = value;
                Invalidate();
            }
        }
    }

    public event EventHandler<PlaylistId>? RenameRequested;

    public event EventHandler<PlaylistTabMenuEventArgs>? ContextMenuRequested;

    /// <summary>Kartica je prevučena na novo mesto.</summary>
    public event EventHandler<PlaylistMoveEventArgs>? MoveRequested;

    /// <summary>Fajlovi ili folderi su prevučeni na karticu.</summary>
    public event EventHandler<PlaylistFilesDroppedEventArgs>? FilesDropped;

    /// <summary>Fajlovi ili folderi su prevučeni na traku van kartica: od njih se prave nove plejliste.</summary>
    public event EventHandler<IReadOnlyList<string>>? NewPlaylistFilesDropped;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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

    public PlaylistId? SelectedId => _selected;

    /// <summary>Kartice i izabrana plejlista; traka se pomera tako da izabrana bude vidljiva.</summary>
    public void SetTabs(IReadOnlyList<PlaylistTab> tabs, PlaylistId? selected)
    {
        ArgumentNullException.ThrowIfNull(tabs);

        var changed = !tabs.SequenceEqual(_tabs);
        if (!changed && _selected == selected)
        {
            return;
        }

        _tabs = tabs;
        _selected = selected;
        _widths = [.. tabs.Select(tab => TabStripLayout.GetTabWidth(_skin.MeasureListText(_measureGraphics, tab.Text)))];
        _offset = TabStripLayout.ScrollToTab(_widths, IndexOf(selected), TabsAreaWidth, _offset);
        if (changed)
        {
            CancelDrag();
        }

        Invalidate();
    }

    /// <summary>Širine kartica se mere ponovo (promenjen font skina).</summary>
    public void RemeasureTabs()
    {
        _widths = [.. _tabs.Select(tab => TabStripLayout.GetTabWidth(_skin.MeasureListText(_measureGraphics, tab.Text)))];
        _offset = TabStripLayout.ScrollToTab(_widths, IndexOf(_selected), TabsAreaWidth, _offset);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _measureGraphics.Dispose();
            _measureBitmap.Dispose();
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _offset = TabStripLayout.ScrollToTab(_widths, IndexOf(_selected), TabsAreaWidth, _offset);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        graphics.ScaleTransform(_zoom, _zoom);

        var size = SkinSize;
        _skin.DrawWindowBackground(graphics, new Rectangle(Point.Empty, size));

        var state = graphics.Save();
        graphics.SetClip(new Rectangle(0, 0, TabsAreaWidth, size.Height));

        var bounds = TabStripLayout.GetTabBounds(_widths, size.Height);
        for (var i = 0; i < _tabs.Count; i++)
        {
            var tab = bounds[i];
            tab.Offset(-_offset, 0);
            if (tab.Right < 0 || tab.Left > TabsAreaWidth)
            {
                continue;
            }

            _skin.DrawTab(graphics, tab, _tabs[i].Text, _tabs[i].Id == _selected);
        }

        if (_isDragging)
        {
            var x = TabStripLayout.GetDropMarkerX(_widths, _offset, _pressedTab, _dropIndex);
            using var brush = new SolidBrush(_skin.List.DropMarker);
            graphics.FillRectangle(brush, x - (DropMarkerWidth / 2), 0, DropMarkerWidth, size.Height);
        }

        graphics.Restore(state);
        _skin.DrawGlyphButton(graphics, TabStripLayout.GetAddButton(size.Width, size.Height), SkinGlyph.Add, _isAddPressed);
        _skin.DrawTransitionToggle(graphics, TabStripLayout.GetTransitionToggle(size.Width, size.Height), _isTransitionOn, _isTogglePressed);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDown(e);
        _toolTip.Hide();

        var point = ToSkinPoint(e.Location);
        if (TabStripLayout.GetTransitionToggle(SkinSize.Width, SkinSize.Height).Contains(point))
        {
            if (e.Button == MouseButtons.Left)
            {
                _isTogglePressed = true;
                Capture = true;
                Invalidate();
            }

            return;
        }

        if (TabStripLayout.GetAddButton(SkinSize.Width, SkinSize.Height).Contains(point))
        {
            if (e.Button == MouseButtons.Left)
            {
                _isAddPressed = true;
                Capture = true;
                Invalidate();
            }

            return;
        }

        var index = TabStripLayout.TabAt(_widths, TabsAreaWidth, _offset, point.X);
        if (index < 0)
        {
            return;
        }

        var id = _tabs[index].Id;
        TabSelected?.Invoke(this, id);

        if (e.Button == MouseButtons.Left)
        {
            _pressedTab = index;
            _pressPoint = e.Location;
            _isDragging = false;
            Capture = true;
        }
        else if (e.Button == MouseButtons.Right)
        {
            ContextMenuRequested?.Invoke(this, new PlaylistTabMenuEventArgs(id, PointToScreen(e.Location)));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);

        if (_pressedTab < 0 || _pressedTab >= _tabs.Count)
        {
            if (!_isAddPressed && !_isTogglePressed)
            {
                var point = ToSkinPoint(e.Location);
                var text = TabStripLayout.GetTransitionToggle(SkinSize.Width, SkinSize.Height).Contains(point)
                    ? (_isTransitionOn ? TransitionOnToolTip : TransitionOffToolTip)
                    : TabStripLayout.GetAddButton(SkinSize.Width, SkinSize.Height).Contains(point)
                        ? WindowToolTips.NewPlaylist
                        : TabStripLayout.TabAt(_widths, TabsAreaWidth, _offset, point.X) >= 0 ? TabToolTip : null;
                _toolTip.Update(text, e.Location);
            }

            return;
        }

        if (!_isDragging && Math.Abs(e.X - _pressPoint.X) < DragThresholdPixels)
        {
            return;
        }

        _isDragging = true;
        _dropIndex = TabStripLayout.DropIndexAt(_widths, _offset, ToSkinPoint(e.Location).X, _pressedTab);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseUp(e);

        if (_isTogglePressed)
        {
            _isTogglePressed = false;
            Capture = false;
            Invalidate();

            if (TabStripLayout.GetTransitionToggle(SkinSize.Width, SkinSize.Height).Contains(ToSkinPoint(e.Location)))
            {
                _toolTip.Hide();
                TransitionToggleRequested?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        if (_isAddPressed)
        {
            _isAddPressed = false;
            Capture = false;
            Invalidate();

            if (TabStripLayout.GetAddButton(SkinSize.Width, SkinSize.Height).Contains(ToSkinPoint(e.Location)))
            {
                AddRequested?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        var dragged = _pressedTab;
        var wasDragging = _isDragging;
        CancelDrag();

        if (wasDragging && dragged >= 0 && dragged < _tabs.Count && _dropIndex != dragged)
        {
            MoveRequested?.Invoke(this, new PlaylistMoveEventArgs(_tabs[dragged].Id, _dropIndex));
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);

        if (!Capture && (_pressedTab >= 0 || _isAddPressed || _isTogglePressed))
        {
            _isAddPressed = false;
            _isTogglePressed = false;
            CancelDrag();
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _toolTip.Hide();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDoubleClick(e);

        var index = TabStripLayout.TabAt(_widths, TabsAreaWidth, _offset, ToSkinPoint(e.Location).X);
        if (e.Button == MouseButtons.Left && index >= 0)
        {
            RenameRequested?.Invoke(this, _tabs[index].Id);
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseWheel(e);

        var steps = Math.Max(1, Math.Abs(e.Delta) / WheelDeltaUnit);
        _offset = TabStripLayout.ClampOffset(_widths, TabsAreaWidth, _offset - (Math.Sign(e.Delta) * steps * WheelStep));
        Invalidate();
    }

    protected override void OnDragOver(DragEventArgs drgevent)
    {
        ArgumentNullException.ThrowIfNull(drgevent);
        base.OnDragOver(drgevent);

        // Na karticu: dodaje u tu plejlistu; bilo gde drugde na traci: nova plejlista sa imenom foldera.
        drgevent.Effect = DroppedFiles.HasFiles(drgevent.Data) ? DragDropEffects.Copy : DragDropEffects.None;
    }

    protected override void OnDragDrop(DragEventArgs drgevent)
    {
        ArgumentNullException.ThrowIfNull(drgevent);
        base.OnDragDrop(drgevent);

        var index = TabAtScreen(drgevent.X, drgevent.Y);
        var paths = DroppedFiles.GetPaths(drgevent.Data);
        if (paths.Count == 0)
        {
            return;
        }

        if (index >= 0)
        {
            FilesDropped?.Invoke(this, new PlaylistFilesDroppedEventArgs(_tabs[index].Id, paths));
        }
        else
        {
            NewPlaylistFilesDropped?.Invoke(this, paths);
        }
    }

    private Size SkinSize => new(Math.Max(1, Width / _zoom), Math.Max(1, Height / _zoom));

    private int TabsAreaWidth => TabStripLayout.GetTabsAreaWidth(SkinSize.Width);

    private Point ToSkinPoint(Point client) => new(client.X / _zoom, client.Y / _zoom);

    private int TabAtScreen(int x, int y) =>
        TabStripLayout.TabAt(_widths, TabsAreaWidth, _offset, ToSkinPoint(PointToClient(new Point(x, y))).X);

    private void CancelDrag()
    {
        var wasDragging = _isDragging;
        _pressedTab = -1;
        _isDragging = false;
        Capture = false;
        if (wasDragging)
        {
            Invalidate();
        }
    }

    private int IndexOf(PlaylistId? id)
    {
        for (var i = 0; i < _tabs.Count; i++)
        {
            if (_tabs[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}
