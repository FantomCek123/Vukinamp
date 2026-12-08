using System.Collections.Frozen;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Settings;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.UI.Settings;
using VukinamP.UI.Shortcuts;
using VukinamP.UI.Skins;
using VukinamP.UI.Windows;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Prozor plejliste: kartice plejlisti (redosled kartica je redosled tranzicije; prevlače se mišem), lista pesama
/// izabrane plejliste, queue (samo kad je uključen u podešavanjima) i mala dugmad sa simbolima (dodaj, ukloni, u queue,
/// meni), sa vremenom plejliste kao u Winampu. Razgovara samo sa <see cref="IPlayer"/>-om; izmene idu kao komande, a
/// prikaz se osvežava na <see cref="IPlayer.StateChanged"/> i tajmerom za vreme.
/// </summary>
internal sealed class PlaylistForm : Form
{
    private const string Caption = "PLAYLIST";
    private const string OriginalOrderText = "Original order (as added)";
    private const string EmptyListText = "Playlist is empty. Click + or drop files here.";
    private const string NoMatchesText = "No tracks match the filter. Esc clears it.";
    private const string FilterPlaceholder = "Filter by title or artist";
    private const int FilterTextInset = 2;
    private const string EmptyQueueText = "Queue is empty";
    private const string DefaultPlaylistName = "Playlist";
    private const string RenameTitle = "Rename playlist";
    private const string RenameLabel = "Playlist name:";
    private const string NewPlaylistTitle = "New playlist";
    private const string MenuKeySeparator = "\t";

    private static readonly CompositeFormat QueueHeaderFormat = CompositeFormat.Parse("QUEUE ({0})");
    private static readonly CompositeFormat TabTextFormat = CompositeFormat.Parse("{0} {1}");
    private static readonly CompositeFormat NewNameFormat = CompositeFormat.Parse("{0} {1}");
    private static readonly CompositeFormat QueuedOneFormat = CompositeFormat.Parse("Queued: {0}");
    private static readonly CompositeFormat QueuedManyFormat = CompositeFormat.Parse("Queued: {0} tracks");

    // Osvežavanje vremena plejliste; crta se samo kad se tekst promeni (jednom u sekundi).
    private const int ProgressIntervalMilliseconds = 250;

    // Windows poruke i odgovori na WM_NCHITTEST.
    private const int WmNcHitTest = 0x0084;
    private const int HtClient = 1;
    private const int HtCaption = 2;
    private const int HtRight = 11;
    private const int HtBottom = 15;
    private const int HtBottomRight = 17;
    private const int LowWordMask = 0xFFFF;
    private const int HighWordShift = 16;
    private const int ResizeBorderSkinPixels = 4;
    private const int WmEnterSizeMove = 0x0231;

    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly ISkin _skin;
    private readonly TrackAdder _adder;
    private readonly Action<string> _notify;
    private readonly Action<ShortcutAction> _forward;
    private readonly PlaylistFiles _files = new();
    private readonly PlaylistTabStrip _tabs;
    private readonly TrackListView _list;
    private readonly TrackListView _queue;
    private readonly TextBox _filterBox;
    private Font _filterFont;
    private readonly ContextMenuStrip _listMenu = new();
    private readonly ContextMenuStrip _trackMenu = new();
    private readonly ContextMenuStrip _queueMenu = new();
    private readonly ContextMenuStrip _tabMenu = new();
    private readonly ContextMenuStrip _sortMenu = new();
    private readonly ToolStripMenuItem _removePlaylistItem;
    private readonly ToolStripMenuItem _moveLeftItem;
    private readonly ToolStripMenuItem _moveRightItem;
    private readonly ToolStripMenuItem _showQueueItem;
    private readonly ToolStripMenuItem _dequeueItem;
    private readonly HoverToolTip _toolTip;
    private readonly System.Windows.Forms.Timer _progressTimer;
    private readonly IMediaDownloadStatus _downloadStatus;
    private int _drawnDownloadVersion;

    private int _zoom;
    private int _textZoom;
    private bool _isPlaced;
    private bool _isActive = true;
    private bool _showQueue;
    private PlaylistWindowPart _pressed;
    private bool _isPressedOver;
    private TrackId? _lastCurrentId;

    // Prozor je bio zalepljen kad je vučenje počelo: lepljenje za glavni prozor se ne primenjuje dok se ne odmakne,
    // pa se prozori razdvajaju bez otpora, a pri približavanju se lepe kao magnet.
    private bool _isReleasingDock;
    private PlaylistId? _displayedId;
    private PlaylistId? _pendingSelect;
    private int _lastIndex;
    private PlaylistSet _playlists = PlaylistSet.Empty;
    private PlayQueue _queueTracks = PlayQueue.Empty;
    private string _summary = string.Empty;
    private string _queueHeader = string.Empty;

    // Filter: prikazane pesme se računaju ponovo samo kad se promeni plejlista ili tekst filtera.
    private ImmutableArray<Track> _filterSource = ImmutableArray<Track>.Empty;
    private string _filterApplied = string.Empty;
    private ImmutableArray<Track> _filtered = ImmutableArray<Track>.Empty;
    private Playlist? _numberedPlaylist;

    // Posle sortiranja lista se pomera do pesme koja svira, kad stigne novi redosled.
    private bool _isScrollToCurrentPending;

    public PlaylistForm(
        IPlayer player,
        ISettings settings,
        ISkin skin,
        TrackAdder adder,
        int zoom,
        int textZoom,
        Action<string> notify,
        Action<ShortcutAction> forward,
        IMediaDownloadStatus downloadStatus)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(adder);
        ArgumentNullException.ThrowIfNull(notify);
        ArgumentNullException.ThrowIfNull(forward);
        ArgumentNullException.ThrowIfNull(downloadStatus);
        ArgumentOutOfRangeException.ThrowIfLessThan(zoom, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(textZoom, 1);

        _player = player;
        _settings = settings;
        _skin = skin;
        _adder = adder;
        _notify = notify;
        _forward = forward;
        _zoom = zoom;
        _textZoom = textZoom;
        _showQueue = settings.GetValue(ShowQueueSetting.Instance);

        Text = Caption;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AllowDrop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        _tabs = new PlaylistTabStrip(skin) { Zoom = ContentZoom };
        _downloadStatus = downloadStatus;
        _list = new TrackListView(skin) { Zoom = ContentZoom, EmptyText = EmptyListText, DownloadStatus = downloadStatus };
        _queue = new TrackListView(skin) { Zoom = ContentZoom, EmptyText = EmptyQueueText, Visible = _showQueue, DownloadStatus = downloadStatus };

        // Polje filtera je prava Windows kontrola (izbor, kopiranje, IME), u bojama i fontu liste.
        _filterFont = skin.CreateListFont(ContentZoom);
        _filterBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = skin.List.Background,
            ForeColor = skin.List.Text,
            Font = _filterFont,
            PlaceholderText = FilterPlaceholder,

            // Fokus dobija samo klikom (ili stavkom "Filter…"); inače bi pri aktiviranju prozora prečice postale kucanje.
            TabStop = false,
        };
        _filterBox.TextChanged += (_, _) => RefreshView();
        Controls.AddRange([_tabs, _filterBox, _list, _queue]);

        _removePlaylistItem = new ToolStripMenuItem("Remove playlist");
        _moveLeftItem = new ToolStripMenuItem("Move left (earlier in transition)");
        _moveRightItem = new ToolStripMenuItem("Move right (later in transition)");
        _showQueueItem = new ToolStripMenuItem("Show queue");
        _dequeueItem = new ToolStripMenuItem("Remove from queue");
        _toolTip = new HoverToolTip(this);
        BuildMenus();

        _tabs.TabSelected += (_, id) => SelectPlaylist(id);
        _tabs.AddRequested += (_, _) => NewPlaylist();

        // Kockica tranzicije: svetli dok tranzicija radi; klik je isključuje, ili uključuje (posle kraja ispočetka).
        _tabs.TransitionToggleRequested += (_, _) => _player.SetTransitionEnabled(!_player.Snapshot.Transition.IsActive);
        _tabs.RenameRequested += (_, id) => RenamePlaylist(id);
        _tabs.ContextMenuRequested += (_, e) => _tabMenu.Show(e.ScreenPoint);
        _tabs.MoveRequested += (_, e) => _player.MovePlaylist(e.PlaylistId, e.ToIndex);
        _tabs.FilesDropped += (_, e) => _adder.AddPaths(this, e.Paths, e.PlaylistId, insertIndex: null);
        _tabs.NewPlaylistFilesDropped += (_, paths) => AddDroppedAsNewPlaylists(paths);

        _list.ItemActivated += (_, e) => PlayFromList(e.Track);
        _list.DeleteRequested += (_, _) => RemoveSelected();
        _list.MoveRequested += OnListMoveRequested;
        _list.ContextMenuRequested += (_, e) => _trackMenu.Show(e.ScreenPoint);
        // Dok je filter uključen, mesto u listi nije mesto u plejlisti, pa prevučeni fajlovi idu na kraj.
        _list.FilesDropped += (_, e) => _adder.AddPaths(this, e.Paths, _tabs.SelectedId, IsFiltering ? null : e.InsertIndex);

        _queue.ItemActivated += (_, e) => _player.PlayTrack(e.Track);
        _queue.DeleteRequested += (_, _) => RemoveFromQueue(_queue.SelectedIds);
        _queue.MoveRequested += (_, e) => _player.MoveTracksInQueue(e.TrackIds, e.InsertIndex);
        _queue.ContextMenuRequested += (_, e) => _queueMenu.Show(e.ScreenPoint);
        _queue.FilesDropped += (_, e) => _adder.EnqueuePaths(this, e.Paths);

        // Pesme se prevlače iz plejliste u queue (dodaju se u red) i iz queue-a u plejlistu (izlaze iz reda).
        _list.DragPartner = _queue;
        _queue.DragPartner = _list;
        _list.TransferRequested += (_, e) => EnqueueAt(e.Tracks, e.TargetIndex);
        _queue.TransferRequested += (_, e) => MoveFromQueueToPlaylist(e.Tracks, e.TargetIndex);

        ApplySizes(PlaylistWindowLayout.DefaultSize);

        foreach (var menu in new[] { _listMenu, _trackMenu, _queueMenu, _tabMenu, _sortMenu })
        {
            MenuShortcutText.Apply(menu.Items);
        }

        _progressTimer = new System.Windows.Forms.Timer { Interval = ProgressIntervalMilliseconds };
        _progressTimer.Tick += (_, _) => UpdateTexts();
        _progressTimer.Start();

        _player.StateChanged += OnPlayerStateChanged;
        _settings.Changed += OnSettingsChanged;
        _skin.FontChanged += OnSkinFontChanged;
        RefreshView();
    }

    /// <summary>Plejlista u koju idu pesme dodate dugmetom "Add" (izabrana kartica).</summary>
    public PlaylistId? TargetPlaylistId => _tabs.SelectedId;

    /// <summary>Uvećanje kao u glavnom prozoru; veličina prozora u pikselima skina ostaje ista.</summary>
    public int Zoom => _zoom;

    /// <summary>
    /// Novo uvećanje prozora (<paramref name="zoom"/>) i slova liste, kartica, filtera i queue-a
    /// (<paramref name="textZoom"/>, ne manje od uvećanja prozora; glavni prozor daje uvećanje iz Double size, pa
    /// se slova ne smanjuju kad se Double size isključi).
    /// </summary>
    public void SetZoom(int zoom, int textZoom)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(zoom, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(textZoom, 1);

        if (zoom == _zoom && textZoom == _textZoom)
        {
            return;
        }

        var skinSize = SkinClientSize;
        _zoom = zoom;
        _textZoom = textZoom;
        _tabs.Zoom = ContentZoom;
        _list.Zoom = ContentZoom;
        _queue.Zoom = ContentZoom;
        ReplaceFilterFont();
        ApplySizes(skinSize);
    }

    /// <summary>Tekst filtera plejliste (prazan: prikazuju se sve pesme).</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string FilterText
    {
        get => _filterBox.Text;
        set => _filterBox.Text = value ?? string.Empty;
    }

    /// <summary>Veličina prozora u pikselima skina (ne zavisi od uvećanja); pamti se u sesiji.</summary>
    public Size SkinSize => SkinClientSize;

    /// <summary>Položaj za sesiju; null dok prozor nije nijednom otvoren ni vraćen (tada nema smislenog položaja).</summary>
    public Point? SavedLocation => _isPlaced ? Location : null;

    /// <summary>
    /// Zapamćen položaj (pikseli ekrana) i veličina (pikseli skina; manja od najmanje se povećava). Posle ovoga
    /// <see cref="ShowBelow"/> ne pomera prozor.
    /// </summary>
    public void Restore(Point? location, Size? skinSize)
    {
        if (skinSize is { } size)
        {
            ApplySizes(size);
        }

        if (location is { } point)
        {
            Location = point;
            _isPlaced = true;
        }
    }

    /// <summary>Prvi put (bez zapamćenog položaja) se otvara zalepljen ispod glavnog prozora.</summary>
    public void ShowBelow(Form main)
    {
        ArgumentNullException.ThrowIfNull(main);

        if (!_isPlaced)
        {
            Location = new Point(main.Left, main.Bottom);
            _isPlaced = true;
        }

        if (!Visible)
        {
            Show(main);
        }
        else
        {
            Activate();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _player.StateChanged -= OnPlayerStateChanged;
            _settings.Changed -= OnSettingsChanged;
            _skin.FontChanged -= OnSkinFontChanged;
            _progressTimer.Dispose();
            _toolTip.Dispose();
            _listMenu.Dispose();
            _trackMenu.Dispose();
            _queueMenu.Dispose();
            _tabMenu.Dispose();
            _sortMenu.Dispose();
            _filterFont.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        // Zatvaranje prozora ga samo sakriva; pravo zatvaranje dolazi sa glavnim prozorom.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnFormClosing(e);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ApplyLayout();
        Invalidate();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _isActive = true;
        Invalidate();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        _isActive = false;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Ceo prozor crta OnPaint.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        graphics.ScaleTransform(_zoom, _zoom);

        var areas = Areas;
        var style = _skin.List;

        _skin.DrawWindowFrame(graphics, new Rectangle(Point.Empty, SkinClientSize));
        _skin.DrawWindowTitleBar(graphics, areas.TitleBar, Caption, _isActive);
        _skin.DrawButton(graphics, SkinButton.Close, areas.CloseButton, IsPressed(PlaylistWindowPart.CloseButton));
        _skin.DrawListFrame(graphics, areas.Filter);
        _skin.DrawGlyphButton(graphics, areas.SortButton, SkinGlyph.Sort, IsPressed(PlaylistWindowPart.SortButton));

        if (_showQueue)
        {
            DrawScaledListText(graphics, _queueHeader, areas.QueueHeader, style.Text, ListTextAlignment.Left);
            _skin.DrawGlyphButton(graphics, areas.HideQueueButton, SkinGlyph.Clear, IsPressed(PlaylistWindowPart.HideQueueButton));
        }

        _skin.DrawGlyphButton(graphics, areas.AddButton, SkinGlyph.Add, IsPressed(PlaylistWindowPart.AddButton));
        _skin.DrawGlyphButton(graphics, areas.RemoveButton, SkinGlyph.Remove, IsPressed(PlaylistWindowPart.RemoveButton));
        _skin.DrawGlyphButton(graphics, areas.EnqueueButton, SkinGlyph.Enqueue, IsPressed(PlaylistWindowPart.EnqueueButton));
        _skin.DrawGlyphButton(graphics, areas.ListMenuButton, SkinGlyph.Menu, IsPressed(PlaylistWindowPart.ListMenuButton));
        _skin.DrawListText(graphics, _summary, areas.Summary, style.Text, ListTextAlignment.Right);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDown(e);

        _toolTip.Hide();
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        var part = HitTest(e.Location);
        if (part is PlaylistWindowPart.None or PlaylistWindowPart.TitleBar)
        {
            return;
        }

        _pressed = part;
        _isPressedOver = true;
        Capture = true;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);

        var part = HitTest(e.Location);
        _toolTip.Update(_pressed == PlaylistWindowPart.None ? WindowToolTips.Get(part) : null, e.Location);

        if (_pressed != PlaylistWindowPart.None)
        {
            _isPressedOver = part == _pressed;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _toolTip.Hide();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseUp(e);

        var released = _pressed;
        var isOver = released != PlaylistWindowPart.None && HitTest(e.Location) == released;
        _pressed = PlaylistWindowPart.None;
        Capture = false;
        Invalidate();

        if (isOver)
        {
            Activate(released);
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);

        if (!Capture && _pressed != PlaylistWindowPart.None)
        {
            _pressed = PlaylistWindowPart.None;
            Invalidate();
        }
    }

    protected override void OnDragOver(DragEventArgs drgevent)
    {
        ArgumentNullException.ThrowIfNull(drgevent);
        base.OnDragOver(drgevent);
        drgevent.Effect = DroppedFiles.HasFiles(drgevent.Data) ? DragDropEffects.Copy : DragDropEffects.None;
    }

    protected override void OnDragDrop(DragEventArgs drgevent)
    {
        ArgumentNullException.ThrowIfNull(drgevent);
        base.OnDragDrop(drgevent);

        var paths = DroppedFiles.GetPaths(drgevent.Data);
        if (paths.Count > 0)
        {
            _adder.AddPaths(this, paths, _tabs.SelectedId, insertIndex: null);
        }
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WmNcHitTest:
                base.WndProc(ref m);
                if (m.Result == HtClient)
                {
                    m.Result = GetHitTestResult(PointToClient(ToScreenPoint(m.LParam)));
                }

                return;

            case WmEnterSizeMove:
                _isReleasingDock = Owner is { } main && WindowSnap.GetDockSide(main.Bounds, Bounds) != DockSide.None;
                break;

            case MovingRect.WmMoving:
                // Lepljenje za glavni prozor i ivice ekrana dok se prozor vuče; zalepljen prozor se prvo slobodno odvaja.
                var moving = MovingRect.Read(m.LParam);
                var snapToMain = Owner is { Visible: true } && !_isReleasingDock;
                if (_isReleasingDock && Owner is { } owner && WindowSnap.Gap(moving, owner.Bounds) > WindowSnap.DefaultDistance)
                {
                    _isReleasingDock = false;
                }

                Rectangle[] targets = snapToMain && Owner is { } target ? [target.Bounds] : [];
                MovingRect.Write(m.LParam, WindowSnap.Snap(moving, targets, Screen.FromRectangle(moving).WorkingArea));
                break;
        }

        base.WndProc(ref m);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // U polju filtera tasteri bez Ctrl i Alt su kucanje (Z, X, strelice…), ne prečice plejera.
        if (_filterBox.Focused)
        {
            if (HandleFilterKey(keyData))
            {
                return true;
            }

            // I Ctrl+Z u polju vraća tekst, ne plejlistu.
            if ((keyData & (Keys.Control | Keys.Alt)) == 0 || keyData == (Keys.Control | Keys.Z))
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }
        }
        else if (keyData == Keys.Escape && IsFiltering)
        {
            FilterText = string.Empty;
            return true;
        }

        var action = ShortcutCatalog.Find(keyData, ShortcutScope.PlaylistEditor);
        switch (action)
        {
            case ShortcutAction.None:
                return base.ProcessCmdKey(ref msg, keyData);
            case ShortcutAction.TogglePlaylistEditor:
                Hide();
                return true;
            case ShortcutAction.AddUrl:
                _adder.AddUrl(this);
                return true;
            case ShortcutAction.ShowShortcuts:
                ShortcutsDialog.Show(this);
                return true;
            case ShortcutAction.NextPlaylist:
                CycleTab(1);
                return true;
            case ShortcutAction.PreviousPlaylist:
                CycleTab(-1);
                return true;
            case ShortcutAction.Enqueue when ActiveControl == _list:
                EnqueueSelected(playNext: false);
                return true;
            case ShortcutAction.PlayNext when ActiveControl == _list:
                EnqueueSelected(playNext: true);
                return true;
        }

        if (PlayerShortcuts.TryExecute(_player, _settings, action))
        {
            return true;
        }

        // Radnje glavnog prozora (npr. dvostruka veličina) rade i odavde.
        _forward(action);
        return true;
    }

    private static Point ToScreenPoint(IntPtr lParam)
    {
        var value = lParam.ToInt64();
        return new Point(unchecked((short)(value & LowWordMask)), unchecked((short)((value >> HighWordShift) & LowWordMask)));
    }

    private static string WithKey(string text, ShortcutAction action)
    {
        var key = ShortcutCatalog.GetKeyText(action);
        return key.Length == 0 ? text : text + MenuKeySeparator + key;
    }

    /// <summary>Da li filter skriva deo plejliste.</summary>
    private bool IsFiltering => PlaylistFilter.IsActive(_filterBox.Text);

    // Esc briše filter (prazan: vraća fokus listi), Enter pušta prvu prikazanu pesmu, strelica dole prelazi u listu.
    private bool HandleFilterKey(Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape:
                if (_filterBox.TextLength > 0)
                {
                    FilterText = string.Empty;
                }
                else
                {
                    _list.Focus();
                }

                return true;
            case Keys.Enter:
                if (_list.Items is [var first, ..])
                {
                    PlayFromList(first);
                }

                return true;
            case Keys.Down:
                _list.Focus();
                return true;
            default:
                return false;
        }
    }

    private Size SkinClientSize => new(Math.Max(1, ClientSize.Width / _zoom), Math.Max(1, ClientSize.Height / _zoom));

    private PlaylistWindowAreas Areas => PlaylistWindowLayout.Compute(SkinClientSize, _showQueue, TextScale);

    // Koliko su kartice, filter, lista i queue uvećani u odnosu na ostatak prozora (bez Double size 2, sa njim 1).
    private int TextScale => Math.Max(1, _textZoom / _zoom);

    // Uvećanje kartica, liste i queue-a (kontrole koje same crtaju): piksel ekrana po pikselu njihovog skina.
    private int ContentZoom => _zoom * TextScale;

    private int SelectedIndex => _tabs.SelectedId is { } id ? _playlists.IndexOf(id) : PlaylistSet.NotFoundIndex;

    private Playlist? SelectedPlaylist =>
        _tabs.SelectedId is { } id && _playlists.TryGet(id, out var playlist) ? playlist : null;

    private Point ToSkinPoint(Point client) => new(client.X / _zoom, client.Y / _zoom);

    private PlaylistWindowPart HitTest(Point client) => PlaylistWindowLayout.HitTest(Areas, ToSkinPoint(client));

    private bool IsPressed(PlaylistWindowPart part) => _pressed == part && _isPressedOver;

    private int GetHitTestResult(Point client)
    {
        var border = ResizeBorderSkinPixels * _zoom;
        var onRight = client.X >= ClientSize.Width - border;
        var onBottom = client.Y >= ClientSize.Height - border;
        if (onRight && onBottom)
        {
            return HtBottomRight;
        }

        if (onRight)
        {
            return HtRight;
        }

        if (onBottom)
        {
            return HtBottom;
        }

        return HitTest(client) == PlaylistWindowPart.TitleBar ? HtCaption : HtClient;
    }

    private void ApplySizes(Size skinSize)
    {
        var minimum = PlaylistWindowLayout.GetMinimumSize(_showQueue, TextScale);
        MinimumSize = new Size(minimum.Width * _zoom, minimum.Height * _zoom);
        ClientSize = new Size(Math.Max(skinSize.Width, minimum.Width) * _zoom, Math.Max(skinSize.Height, minimum.Height) * _zoom);
        ApplyLayout();
        Invalidate();
    }

    private void ApplyLayout()
    {
        var areas = Areas;
        _tabs.Bounds = Scale(areas.Tabs);
        _list.Bounds = Scale(areas.List);

        // Polje filtera unutar okvira, vertikalno na sredini (visinu određuje font).
        var filterInset = (PlaylistWindowLayout.FrameThickness + FilterTextInset) * TextScale;
        var filter = Scale(Rectangle.Inflate(areas.Filter, -filterInset, -PlaylistWindowLayout.FrameThickness));
        var height = Math.Min(_filterBox.PreferredHeight, filter.Height);
        _filterBox.Bounds = new Rectangle(filter.X, filter.Y + ((filter.Height - height) / 2), filter.Width, height);
        _queue.Bounds = Scale(areas.Queue);
        _queue.Visible = _showQueue;
    }

    // Tekst liste uvećan kao lista (natpis queue-a), u delu prozora zadatom u pikselima skina prozora.
    private void DrawScaledListText(Graphics graphics, string text, Rectangle bounds, Color color, ListTextAlignment alignment)
    {
        var scale = TextScale;
        if (scale == 1)
        {
            _skin.DrawListText(graphics, text, bounds, color, alignment);
            return;
        }

        var state = graphics.Save();
        try
        {
            graphics.TranslateTransform(bounds.X, bounds.Y);
            graphics.ScaleTransform(scale, scale);
            _skin.DrawListText(graphics, text, new Rectangle(0, 0, bounds.Width / scale, bounds.Height / scale), color, alignment);
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    private Rectangle Scale(Rectangle skinBounds) =>
        new(skinBounds.X * _zoom, skinBounds.Y * _zoom, skinBounds.Width * _zoom, skinBounds.Height * _zoom);

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (!e.Changes.Any(change => change.Definition == ShowQueueSetting.Instance))
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(ApplyQueueVisibility);
        }
        else
        {
            ApplyQueueVisibility();
        }
    }

    private void ApplyQueueVisibility()
    {
        if (IsDisposed)
        {
            return;
        }

        _showQueue = _settings.GetValue(ShowQueueSetting.Instance);
        ApplySizes(SkinClientSize);
        UpdateTexts();
    }

    private void BuildMenus()
    {
        var addUrl = new ToolStripMenuItem(WithKey("Add URL…", ShortcutAction.AddUrl));
        addUrl.Click += (_, _) => _adder.AddUrl(this);
        var searchFiles = new ToolStripMenuItem(WithKey("Search files…", ShortcutAction.ShowSearch));
        searchFiles.Click += (_, _) => _forward(ShortcutAction.ShowSearch);
        var newPlaylist = new ToolStripMenuItem("New playlist");
        newPlaylist.Click += (_, _) => NewPlaylist();
        var rename = new ToolStripMenuItem("Rename…");
        rename.Click += (_, _) => RenameSelectedPlaylist();
        _removePlaylistItem.Click += (_, _) => RemoveSelectedPlaylist();
        _moveLeftItem.Click += (_, _) => MoveSelectedPlaylist(-1);
        _moveRightItem.Click += (_, _) => MoveSelectedPlaylist(1);
        var load = new ToolStripMenuItem("Load M3U…");
        load.Click += (_, _) => LoadPlaylists();
        var save = new ToolStripMenuItem("Save as M3U…");
        save.Click += (_, _) => SavePlaylist();
        var clear = new ToolStripMenuItem("Clear playlist");
        clear.Click += (_, _) => ClearSelectedPlaylist();

        // Sortiranje odmah trajno menja redosled (kao u Winampu); pesma koja svira ostaje trenutna. Isti izbor je i na
        // dugmetu desno od filtera (stavka može da bude samo u jednom meniju, pa se pravi dvaput).
        var sort = new ToolStripMenuItem("Sort");
        sort.DropDownItems.AddRange(CreateSortItems());
        sort.DropDownOpening += (_, _) => UpdateOriginalOrderItem(sort.DropDownItems);
        _sortMenu.Items.AddRange(CreateSortItems());
        _sortMenu.Opening += (_, _) => UpdateOriginalOrderItem(_sortMenu.Items);
        var undo = new ToolStripMenuItem(WithKey("Undo", ShortcutAction.Undo));
        undo.Click += (_, _) => _forward(ShortcutAction.Undo);
        var filterItem = new ToolStripMenuItem("Filter…");
        filterItem.Click += (_, _) =>
        {
            _filterBox.Focus();
            _filterBox.SelectAll();
        };
        _showQueueItem.Click += (_, _) => _settings.Set(ShowQueueSetting.Instance, !_showQueue);
        var preferences = new ToolStripMenuItem(WithKey("Preferences…", ShortcutAction.ShowPreferences));
        preferences.Click += (_, _) => _forward(ShortcutAction.ShowPreferences);
        var shortcuts = new ToolStripMenuItem(WithKey("Keyboard shortcuts…", ShortcutAction.ShowShortcuts));
        shortcuts.Click += (_, _) => ShortcutsDialog.Show(this);

        _listMenu.Items.AddRange(
        [
            addUrl, searchFiles, undo, new ToolStripSeparator(), newPlaylist, rename, _removePlaylistItem, new ToolStripSeparator(), _moveLeftItem, _moveRightItem,
            new ToolStripSeparator(), sort, filterItem, new ToolStripSeparator(), load, save, clear, new ToolStripSeparator(),
            _showQueueItem, preferences, shortcuts,
        ]);
        _listMenu.Opening += (_, _) =>
        {
            var index = SelectedIndex;
            _removePlaylistItem.Enabled = _playlists.Count > 1;
            _moveLeftItem.Enabled = index > 0;
            _moveRightItem.Enabled = index >= 0 && index < _playlists.Count - 1;
            _showQueueItem.Checked = _showQueue;
            undo.Enabled = _player.Snapshot.CanUndo;
        };

        // Stavka može da bude samo u jednom meniju, pa kartica ima svoj skup sa istim ponašanjem.
        _tabMenu.Items.AddRange(
        [
            CreateItem("Rename…", RenameSelectedPlaylist),
            CreateItem("Remove playlist", RemoveSelectedPlaylist, out var tabRemove),
            new ToolStripSeparator(),
            CreateItem("Move left (earlier in transition)", () => MoveSelectedPlaylist(-1), out var tabLeft),
            CreateItem("Move right (later in transition)", () => MoveSelectedPlaylist(1), out var tabRight),
            new ToolStripSeparator(),
            CreateItem("Save as M3U…", SavePlaylist),
            CreateItem("Clear playlist", ClearSelectedPlaylist),
        ]);
        _tabMenu.Opening += (_, _) =>
        {
            var index = SelectedIndex;
            tabRemove.Enabled = _playlists.Count > 1;
            tabLeft.Enabled = index > 0;
            tabRight.Enabled = index >= 0 && index < _playlists.Count - 1;
        };

        _dequeueItem.Click += (_, _) => RemoveFromQueue(_list.SelectedIds);
        _trackMenu.Items.AddRange(
        [
            CreateItem("Play\tEnter", () => PlayFirstSelected(_list, fromPlaylist: true)),
            CreateItem(WithKey("Add to queue", ShortcutAction.Enqueue), () => EnqueueSelected(playNext: false)),
            CreateItem(WithKey("Play next", ShortcutAction.PlayNext), () => EnqueueSelected(playNext: true)),
            _dequeueItem,
            new ToolStripSeparator(),
            CreateItem("Remove from playlist\tDel", RemoveSelected),
            new ToolStripSeparator(),
            CreateItem("Select all\tCtrl+A", _list.SelectAll),
        ]);
        _trackMenu.Opening += (_, _) => _dequeueItem.Enabled = _list.SelectedIds.Any(_queueTracks.Contains);

        _queueMenu.Items.AddRange(
        [
            CreateItem("Play\tEnter", () => PlayFirstSelected(_queue, fromPlaylist: false)),
            CreateItem("Remove from queue\tDel", () => RemoveFromQueue(_queue.SelectedIds)),
            CreateItem("Clear queue", _player.ClearQueue),
            new ToolStripSeparator(),
            CreateItem("Select all\tCtrl+A", _queue.SelectAll),
        ]);
    }

    private ToolStripItem[] CreateSortItems() =>
    [
        CreateItem("Sort by title", () => SortSelectedPlaylist(PlaylistSortOrder.Title)),
        CreateItem("Sort by artist", () => SortSelectedPlaylist(PlaylistSortOrder.Artist)),
        CreateItem("Sort by file name", () => SortSelectedPlaylist(PlaylistSortOrder.FileName)),
        CreateItem("Sort by path and file name", () => SortSelectedPlaylist(PlaylistSortOrder.Path)),
        CreateItem("Sort by length", () => SortSelectedPlaylist(PlaylistSortOrder.Duration)),
        new ToolStripSeparator(),
        CreateItem("Reverse list", () => SortSelectedPlaylist(PlaylistSortOrder.Reverse)),
        CreateItem("Randomize list", () => SortSelectedPlaylist(PlaylistSortOrder.Random)),
        new ToolStripSeparator(),
        CreateOriginalOrderItem(),
    ];

    // Vraća redosled kojim su pesme dodate; siva dok plejlista nije sortirana (nema šta da se vrati).
    private ToolStripMenuItem CreateOriginalOrderItem()
    {
        var item = CreateItem(OriginalOrderText, () => SortSelectedPlaylist(PlaylistSortOrder.Original));
        item.Tag = PlaylistSortOrder.Original;
        return item;
    }

    private void UpdateOriginalOrderItem(ToolStripItemCollection items)
    {
        foreach (var item in items.OfType<ToolStripMenuItem>())
        {
            if (item.Tag is PlaylistSortOrder.Original)
            {
                item.Enabled = SelectedPlaylist?.IsSorted ?? false;
            }
        }
    }

    private static ToolStripMenuItem CreateItem(string text, Action action) => CreateItem(text, action, out _);

    private static ToolStripMenuItem CreateItem(string text, Action action, out ToolStripMenuItem item)
    {
        item = new ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    private void Activate(PlaylistWindowPart part)
    {
        switch (part)
        {
            case PlaylistWindowPart.CloseButton:
                Hide();
                break;
            case PlaylistWindowPart.AddButton:
                _forward(ShortcutAction.ShowSearch);
                break;
            case PlaylistWindowPart.RemoveButton:
                RemoveSelected();
                break;
            case PlaylistWindowPart.EnqueueButton:
                EnqueueSelected(playNext: false);
                break;
            case PlaylistWindowPart.ListMenuButton:
                var button = Areas.ListMenuButton;
                _listMenu.Show(PointToScreen(new Point(button.Left * _zoom, button.Top * _zoom)), ToolStripDropDownDirection.AboveRight);
                break;
            case PlaylistWindowPart.HideQueueButton:
                // X zatvara queue (kao "Show queue" u meniju); pesme ostaju u redu. Prazni ga "Clear queue" (desni klik).
                _settings.Set(ShowQueueSetting.Instance, false);
                break;
            case PlaylistWindowPart.SortButton:
                var sortButton = Areas.SortButton;
                _sortMenu.Show(PointToScreen(new Point(sortButton.Right * _zoom, sortButton.Bottom * _zoom)), ToolStripDropDownDirection.BelowLeft);
                break;
        }
    }

    private void OnPlayerStateChanged(object? sender, EventArgs e) => RefreshView();

    // Nov font teksta ("Window font"): polje filtera, širine kartica i liste.
    private void OnSkinFontChanged(object? sender, EventArgs e)
    {
        if (IsDisposed)
        {
            return;
        }

        ReplaceFilterFont();
        _tabs.RemeasureTabs();
        _list.Invalidate();
        _queue.Invalidate();
        Invalidate();
    }

    private void ReplaceFilterFont()
    {
        var oldFont = _filterFont;
        _filterFont = _skin.CreateListFont(ContentZoom);
        _filterBox.Font = _filterFont;
        oldFont.Dispose();
    }

    private void RefreshView()
    {
        if (IsDisposed)
        {
            return;
        }

        var snapshot = _player.Snapshot;
        _playlists = snapshot.Playlists;

        var tabs = new List<PlaylistTab>(_playlists.Count);
        for (var i = 0; i < _playlists.Count; i++)
        {
            tabs.Add(new PlaylistTab(_playlists[i].Id, string.Format(CultureInfo.CurrentCulture, TabTextFormat, i + 1, _playlists[i].Name)));
        }

        var selected = ChooseSelected();
        _tabs.SetTabs(tabs, selected);
        _tabs.IsTransitionOn = snapshot.Transition.IsActive;
        _pendingSelect = null;

        var isFiltering = IsFiltering;
        _list.AllowReorder = !isFiltering;
        var emptyText = isFiltering ? NoMatchesText : EmptyListText;
        if (!string.Equals(_list.EmptyText, emptyText, StringComparison.Ordinal))
        {
            _list.EmptyText = emptyText;
        }

        if (selected is { } id && _playlists.TryGet(id, out var playlist))
        {
            _lastIndex = _playlists.IndexOf(id);
            var shown = GetShownTracks(playlist);
            SetRowNumbers(isFiltering ? playlist : null);
            if (_displayedId != id)
            {
                _displayedId = id;

                // Posle kraja tranzicije sledeća pesma dolazi iz plejliste koja je otvorena.
                _player.SetOpenPlaylist(id);
                _list.ShowNewList(shown);
                if (snapshot.Track is { } playing)
                {
                    _list.ScrollToTop(_list.IndexOf(playing.Id));
                }
            }
            else
            {
                var isReordered = _isScrollToCurrentPending && shown != _list.Items;
                _list.SetItems(shown);
                if (isReordered && snapshot.Track is { } playing)
                {
                    _isScrollToCurrentPending = false;
                    _list.ScrollToTop(_list.IndexOf(playing.Id));
                }
            }
        }
        else
        {
            if (_displayedId is not null)
            {
                _player.SetOpenPlaylist(null);
            }

            _displayedId = null;
            SetRowNumbers(null);
            _list.ShowNewList(ImmutableArray<Track>.Empty);
        }

        if (!ReferenceEquals(snapshot.Queue, _queueTracks))
        {
            _queueTracks = snapshot.Queue;
            _queue.SetItems(snapshot.Queue.Tracks);
            _list.SetQueuePositions(snapshot.Queue.Tracks.Select((track, index) => (track.Id, index)).ToFrozenDictionary(entry => entry.Id, entry => entry.index + 1));
        }

        var currentId = snapshot.Track?.Id;
        _list.SetCurrent(currentId);
        _queue.SetCurrent(currentId);

        // Pesma koja je upravo počela (bilo kako izabrana) postaje prvi vidljiv red, ako je u prikazanoj plejlisti.
        if (currentId != _lastCurrentId)
        {
            _lastCurrentId = currentId;
            if (currentId is { } playing)
            {
                _list.ScrollToTop(_list.IndexOf(playing));
            }
        }

        UpdateTexts();
    }

    // Pesme plejliste koje filter propušta; isti niz dok se plejlista i tekst ne promene (lista se tada ne crta ponovo).
    private ImmutableArray<Track> GetShownTracks(Playlist playlist)
    {
        var text = _filterBox.Text;
        if (!PlaylistFilter.IsActive(text))
        {
            return playlist.Tracks;
        }

        if (playlist.Tracks != _filterSource || !string.Equals(text, _filterApplied, StringComparison.Ordinal))
        {
            _filterSource = playlist.Tracks;
            _filterApplied = text;
            _filtered = PlaylistFilter.Apply(playlist.Tracks, text);
        }

        return _filtered;
    }

    // Dok filter skriva redove, broj u redu je mesto u celoj plejlisti; menja se samo kad se plejlista promeni.
    private void SetRowNumbers(Playlist? numbered)
    {
        if (!ReferenceEquals(numbered, _numberedPlaylist))
        {
            _numberedPlaylist = numbered;
            _list.SetRowNumbers(numbered is null ? null : numbered.IndexOf);
        }
    }

    private void SortSelectedPlaylist(PlaylistSortOrder order)
    {
        if (_tabs.SelectedId is { } id)
        {
            _isScrollToCurrentPending = true;
            _player.SortPlaylist(id, order);
        }
    }

    // Tek napravljena plejlista, pa izabrana kartica, pa ista pozicija (kad je izabrana uklonjena), pa prva.
    private PlaylistId? ChooseSelected()
    {
        if (_playlists.IsEmpty)
        {
            return null;
        }

        if (_pendingSelect is { } pending && _playlists.Contains(pending))
        {
            return pending;
        }

        if (_tabs.SelectedId is { } current && _playlists.Contains(current))
        {
            return current;
        }

        return _playlists[Math.Clamp(_lastIndex, 0, _playlists.Count - 1)].Id;
    }

    // Vreme plejliste: koliko je odslušano do mesta u trenutnoj pesmi (ako je u ovoj plejlisti) od ukupnog.
    private void UpdateTexts()
    {
        if (IsDisposed)
        {
            return;
        }

        // Zbir je uvek za celu plejlistu, i kad filter skriva deo.
        var snapshot = _player.Snapshot;
        var items = SelectedPlaylist?.Tracks ?? ImmutableArray<Track>.Empty;
        var currentIndex = snapshot.Track is { } track && snapshot.Status != PlayerStatus.Stopped && SelectedPlaylist is { } playlist
            ? playlist.IndexOf(track.Id)
            : -1;

        // Napredak skidanja i promene keša: liste se crtaju ponovo samo kad se stanje promenilo.
        var downloadVersion = _downloadStatus.Version;
        if (downloadVersion != _drawnDownloadVersion)
        {
            _drawnDownloadVersion = downloadVersion;
            _list.Invalidate();
            _queue.Invalidate();
        }

        var summary = PlaylistSummary.FormatProgress(items, currentIndex, snapshot.Position);
        var queueHeader = string.Format(CultureInfo.CurrentCulture, QueueHeaderFormat, _queue.ItemCount);
        if (summary != _summary || queueHeader != _queueHeader)
        {
            _summary = summary;
            _queueHeader = queueHeader;
            Invalidate(Scale(Rectangle.Union(Areas.Summary, Areas.QueueHeader)));
        }
    }

    private void SelectPlaylist(PlaylistId id)
    {
        if (_tabs.SelectedId == id)
        {
            return;
        }

        _pendingSelect = id;
        RefreshView();
    }

    private void CycleTab(int direction)
    {
        if (_playlists.Count < 2)
        {
            return;
        }

        var index = Math.Max(0, SelectedIndex);
        SelectPlaylist(_playlists[(index + direction + _playlists.Count) % _playlists.Count].Id);
    }

    private void PlayFromList(Track track) => _player.PlayTrack(track, _tabs.SelectedId);

    private void PlayFirstSelected(TrackListView view, bool fromPlaylist)
    {
        if (view.SelectedTracks is [var first, ..])
        {
            _player.PlayTrack(first, fromPlaylist ? _tabs.SelectedId : null);
        }
    }

    private void RemoveSelected()
    {
        var ids = _list.SelectedIds;
        if (ids.Count > 0 && _tabs.SelectedId is { } id)
        {
            _player.RemoveTracks(id, ids);
        }
    }

    private void RemoveFromQueue(IReadOnlyList<TrackId> ids)
    {
        foreach (var id in ids)
        {
            _player.RemoveFromQueue(id);
        }
    }

    // "Play next" ubacuje na početak, pa se ide unazad da izabrane ostanu u istom redosledu. Kad se queue ne vidi,
    // dodavanje se javlja u natpisu glavnog prozora.
    private void EnqueueSelected(bool playNext)
    {
        var tracks = _list.SelectedTracks;
        if (tracks.Count == 0)
        {
            return;
        }

        if (playNext)
        {
            for (var i = tracks.Count - 1; i >= 0; i--)
            {
                _player.PlayNext(tracks[i]);
            }
        }
        else
        {
            foreach (var track in tracks)
            {
                _player.Enqueue(track);
            }
        }

        if (!_showQueue)
        {
            _notify(tracks.Count == 1
                ? string.Format(CultureInfo.CurrentCulture, QueuedOneFormat, TrackRowText.GetName(tracks[0]))
                : string.Format(CultureInfo.CurrentCulture, QueuedManyFormat, tracks.Count));
        }
    }

    // Prevučeno iz plejliste u queue: pesme idu u red na mesto spuštanja (već u redu se samo premeštaju).
    private void EnqueueAt(IReadOnlyList<Track> tracks, int targetIndex)
    {
        var queueCount = _queueTracks.Count;
        foreach (var track in tracks)
        {
            _player.Enqueue(track);
        }

        if (targetIndex >= 0 && targetIndex < queueCount)
        {
            _player.MoveTracksInQueue([.. tracks.Select(track => track.Id)], targetIndex);
        }
    }

    // Prevučeno iz queue-a u plejlistu: pesme izlaze iz reda; koje nisu u plejlisti dodaju se, i sve idu na mesto
    // spuštanja (dok filter skriva redove, mesto nije poznato, pa nove idu na kraj).
    private void MoveFromQueueToPlaylist(IReadOnlyList<Track> tracks, int targetIndex)
    {
        if (_tabs.SelectedId is not { } id || SelectedPlaylist is not { } playlist)
        {
            return;
        }

        _player.AddTracks(id, tracks);
        if (targetIndex >= 0 && !IsFiltering && targetIndex < playlist.Count)
        {
            _player.MoveTracks(id, [.. tracks.Select(track => track.Id)], targetIndex);
        }

        RemoveFromQueue([.. tracks.Select(track => track.Id)]);
        _adder.LoadMetadata(tracks);
    }

    private void OnListMoveRequested(object? sender, TracksMoveEventArgs e)
    {
        if (_tabs.SelectedId is { } id)
        {
            _player.MoveTracks(id, e.TrackIds, e.InsertIndex);
        }
    }

    // Nova plejlista odmah traži ime; odustajanje je ne pravi.
    private void NewPlaylist()
    {
        var suggested = string.Format(CultureInfo.CurrentCulture, NewNameFormat, DefaultPlaylistName, _playlists.Count + 1);
        if (TextPrompt.Ask(this, NewPlaylistTitle, RenameLabel, suggested) is not { } name)
        {
            return;
        }

        var playlist = Playlist.Create(name);
        _pendingSelect = playlist.Id;
        _player.AddPlaylist(playlist);
    }

    // Folder prevučen van kartica: nova plejlista sa imenom foldera; prikazuje se prva napravljena.
    private void AddDroppedAsNewPlaylists(IReadOnlyList<string> paths)
    {
        var isFirst = true;
        _adder.AddPathsAsNewPlaylists(this, paths, id =>
        {
            if (isFirst)
            {
                isFirst = false;
                _pendingSelect = id;
            }
        });
    }

    private void RenameSelectedPlaylist()
    {
        if (_tabs.SelectedId is { } id)
        {
            RenamePlaylist(id);
        }
    }

    private void RenamePlaylist(PlaylistId id)
    {
        if (_playlists.TryGet(id, out var playlist) && TextPrompt.Ask(this, RenameTitle, RenameLabel, playlist.Name) is { } name)
        {
            _player.RenamePlaylist(id, name);
        }
    }

    private void RemoveSelectedPlaylist()
    {
        if (SelectedPlaylist is not { } playlist || _playlists.Count <= 1)
        {
            return;
        }

        // Bez pitanja: fajlovi na disku se ne diraju, uklanja se samo plejlista iz programa.
        _player.RemovePlaylist(playlist.Id);
    }

    private void MoveSelectedPlaylist(int direction)
    {
        var index = SelectedIndex;
        var target = index + direction;
        if (index >= 0 && target >= 0 && target < _playlists.Count)
        {
            _player.MovePlaylist(_playlists[index].Id, target);
        }
    }

    private void ClearSelectedPlaylist()
    {
        if (_tabs.SelectedId is { } id)
        {
            _player.ClearPlaylist(id);
        }
    }

    private async void LoadPlaylists()
    {
        var loaded = await _files.OpenAsync(this);
        if (IsDisposed || loaded.Count == 0)
        {
            return;
        }

        foreach (var playlist in loaded)
        {
            _player.AddPlaylist(playlist);
            _adder.LoadMetadata(playlist.Tracks);
        }

        _pendingSelect = loaded[0].Id;
    }

    private async void SavePlaylist()
    {
        if (SelectedPlaylist is { } playlist)
        {
            await _files.SaveAsync(this, playlist);
        }
    }
}
