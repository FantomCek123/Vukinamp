using System.Drawing.Drawing2D;
using System.Drawing.Text;
using VuknamP.Core.Playlists;
using VuknamP.UI.Skins;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>
/// Traka sa karticama plejlisti, po redosledu tranzicije, i dugmetom "+" za novu. Klik bira plejlistu, dvoklik traži
/// preimenovanje, desni klik meni, točkić pomera traku kad kartice ne staju.
/// </summary>
public sealed class PlaylistTabStrip : Control
{
    private const string AddText = "+";
    private const int WheelStep = 30;
    private const int WheelDeltaUnit = 120;

    private readonly ISkin _skin;
    private readonly Bitmap _measureBitmap = new(1, 1);
    private readonly Graphics _measureGraphics;

    private IReadOnlyList<PlaylistTab> _tabs = [];
    private List<int> _widths = [];
    private PlaylistId? _selected;
    private int _offset;
    private bool _isAddPressed;
    private int _zoom = 1;

    public PlaylistTabStrip(ISkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);

        _skin = skin;
        _measureGraphics = Graphics.FromImage(_measureBitmap);
        _measureGraphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = false;
    }

    public event EventHandler<PlaylistId>? TabSelected;

    public event EventHandler? AddRequested;

    public event EventHandler<PlaylistId>? RenameRequested;

    public event EventHandler<PlaylistTabMenuEventArgs>? ContextMenuRequested;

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

    public PlaylistId? SelectedId => _selected;

    /// <summary>Kartice i izabrana plejlista; traka se pomera tako da izabrana bude vidljiva.</summary>
    public void SetTabs(IReadOnlyList<PlaylistTab> tabs, PlaylistId? selected)
    {
        ArgumentNullException.ThrowIfNull(tabs);

        var changed = !tabs.SequenceEqual(_tabs);
        var selectionChanged = _selected != selected;
        if (!changed && !selectionChanged)
        {
            return;
        }

        _tabs = tabs;
        _selected = selected;
        _widths = [.. tabs.Select(tab => TabStripLayout.GetTabWidth(_skin.MeasureListText(_measureGraphics, tab.Text)))];
        _offset = TabStripLayout.ScrollToTab(_widths, IndexOf(selected), TabsAreaWidth, _offset);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _measureGraphics.Dispose();
            _measureBitmap.Dispose();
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
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        graphics.ScaleTransform(_zoom, _zoom);

        var height = SkinSize.Height;
        var state = graphics.Save();
        graphics.SetClip(new Rectangle(0, 0, TabsAreaWidth, height));

        var bounds = TabStripLayout.GetTabBounds(_widths, height);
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

        graphics.Restore(state);
        _skin.DrawTextButton(graphics, TabStripLayout.GetAddButton(SkinSize.Width, height), AddText, _isAddPressed);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDown(e);

        var point = ToSkinPoint(e.Location);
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
        if (e.Button == MouseButtons.Left)
        {
            TabSelected?.Invoke(this, id);
        }
        else if (e.Button == MouseButtons.Right)
        {
            TabSelected?.Invoke(this, id);
            ContextMenuRequested?.Invoke(this, new PlaylistTabMenuEventArgs(id, PointToScreen(e.Location)));
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseUp(e);

        if (!_isAddPressed)
        {
            return;
        }

        _isAddPressed = false;
        Capture = false;
        Invalidate();

        if (TabStripLayout.GetAddButton(SkinSize.Width, SkinSize.Height).Contains(ToSkinPoint(e.Location)))
        {
            AddRequested?.Invoke(this, EventArgs.Empty);
        }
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

    private Size SkinSize => new(Math.Max(1, Width / _zoom), Math.Max(1, Height / _zoom));

    private int TabsAreaWidth => TabStripLayout.GetTabsAreaWidth(SkinSize.Width);

    private Point ToSkinPoint(Point client) => new(client.X / _zoom, client.Y / _zoom);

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
