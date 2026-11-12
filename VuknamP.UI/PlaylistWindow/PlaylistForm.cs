using System.Collections.Immutable;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using VuknamP.Core.Playlists;
using VuknamP.Core.Settings;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Player;
using VuknamP.Playback.Playlists;
using VuknamP.UI.Skins;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>
/// Prozor plejliste: kartice plejlisti (redosled kartica je redosled tranzicije), lista pesama izabrane plejliste,
/// queue koji je uvek vidljiv, i dugmad za dodavanje, uklanjanje i upravljanje plejlistama (nova, preimenuj, ukloni,
/// pomeri, učitaj i sačuvaj M3U). Razgovara samo sa <see cref="IPlayer"/>-om; sve izmene idu kao komande, a prikaz se
/// osvežava na <see cref="IPlayer.StateChanged"/>.
/// </summary>
internal sealed class PlaylistForm : Form
{
    private const string Caption = "PLEJLISTA";
    private const string ProductTitle = "VuknamP";
    private const string AddText = "Dodaj…";
    private const string RemoveText = "Ukloni";
    private const string EnqueueText = "U red";
    private const string ListMenuText = "Lista ▾";
    private const string ClearQueueText = "Očisti";
    private const string EmptyListText = "Plejlista je prazna. Dodaj pesme dugmetom Dodaj… ili prevuci fajlove.";
    private const string EmptyQueueText = "Red je prazan (izaberi pesme u plejlisti, pa Q ili dugme U red)";
    private const string DefaultPlaylistName = "Plejlista";
    private const string RenameTitle = "Preimenuj plejlistu";
    private const string RenameLabel = "Ime plejliste:";

    private static readonly CompositeFormat QueueHeaderFormat = CompositeFormat.Parse("RED ZA PUŠTANJE ({0})");
    private static readonly CompositeFormat TabTextFormat = CompositeFormat.Parse("{0} {1}");
    private static readonly CompositeFormat NewNameFormat = CompositeFormat.Parse("{0} {1}");
    private static readonly CompositeFormat RemoveConfirmFormat =
        CompositeFormat.Parse("Ukloniti plejlistu '{0}' i njenih {1} pesama iz programa? Fajlovi na disku se ne brišu.");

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
    private const int DpiPerZoomStep = 96;

    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly ISkin _skin;
    private readonly TrackAdder _adder;
    private readonly PlaylistFiles _files = new();
    private readonly PlaylistTabStrip _tabs;
    private readonly TrackListView _list;
    private readonly TrackListView _queue;
    private readonly ContextMenuStrip _listMenu = new();
    private readonly ContextMenuStrip _trackMenu = new();
    private readonly ContextMenuStrip _queueMenu = new();
    private readonly ContextMenuStrip _tabMenu = new();
    private readonly ToolStripMenuItem _removePlaylistItem;
    private readonly ToolStripMenuItem _moveLeftItem;
    private readonly ToolStripMenuItem _moveRightItem;
    private readonly ToolStripMenuItem _saveItem;

    private int _zoom;
    private bool _isActive = true;
    private PlaylistWindowPart _pressed;
    private bool _isPressedOver;
    private PlaylistId? _displayedId;
    private PlaylistId? _pendingSelect;
    private int _lastIndex;
    private PlaylistSet _playlists = PlaylistSet.Empty;
    private string _summary = string.Empty;
    private string _queueHeader = string.Empty;

    public PlaylistForm(IPlayer player, ISettings settings, ISkin skin, TrackAdder adder, int zoom)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(adder);
        ArgumentOutOfRangeException.ThrowIfLessThan(zoom, 1);

        _player = player;
        _settings = settings;
        _skin = skin;
        _adder = adder;
        _zoom = zoom;

        Text = Caption;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        _tabs = new PlaylistTabStrip(skin) { Zoom = zoom };
        _list = new TrackListView(skin) { Zoom = zoom, EmptyText = EmptyListText };
        _queue = new TrackListView(skin) { Zoom = zoom, EmptyText = EmptyQueueText };
        Controls.AddRange([_tabs, _list, _queue]);

        _removePlaylistItem = new ToolStripMenuItem("Ukloni plejlistu");
        _moveLeftItem = new ToolStripMenuItem("Pomeri ulevo (ranije u tranziciji)");
        _moveRightItem = new ToolStripMenuItem("Pomeri udesno (kasnije u tranziciji)");
        _saveItem = new ToolStripMenuItem("Sačuvaj kao M3U…");
        BuildMenus();

        _tabs.TabSelected += (_, id) => SelectPlaylist(id);
        _tabs.AddRequested += (_, _) => NewPlaylist();
        _tabs.RenameRequested += (_, id) => RenamePlaylist(id);
        _tabs.ContextMenuRequested += (_, e) => _tabMenu.Show(e.ScreenPoint);

        _list.ItemActivated += (_, e) => PlayFromList(e.Track);
        _list.DeleteRequested += (_, _) => RemoveSelected();
        _list.MoveRequested += OnListMoveRequested;
        _list.ContextMenuRequested += (_, e) => _trackMenu.Show(e.ScreenPoint);
        _list.SelectionChanged += (_, _) => UpdateTexts();

        _queue.ItemActivated += (_, e) => _player.PlayTrack(e.Track);
        _queue.DeleteRequested += (_, _) => RemoveSelectedFromQueue();
        _queue.MoveRequested += (_, e) => _player.MoveTracksInQueue(e.TrackIds, e.InsertIndex);
        _queue.ContextMenuRequested += (_, e) => _queueMenu.Show(e.ScreenPoint);

        ApplyZoomSizes(PlaylistWindowLayout.DefaultSize);

        _player.StateChanged += OnPlayerStateChanged;
        RefreshView();
    }

    /// <summary>Plejlista u koju idu pesme dodate dugmetom "Dodaj…" (izabrana kartica).</summary>
    public PlaylistId? TargetPlaylistId => _tabs.SelectedId;

    /// <summary>Uvećanje kao u glavnom prozoru; veličina prozora u pikselima skina ostaje ista.</summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Zoom
    {
        get => _zoom;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

            if (value != _zoom)
            {
                var skinSize = SkinClientSize;
                _zoom = value;
                _tabs.Zoom = value;
                _list.Zoom = value;
                _queue.Zoom = value;
                ApplyZoomSizes(skinSize);
            }
        }
    }

    /// <summary>Osnovno uvećanje za ekran: ceo broj piksela ekrana po pikselu skina pri 96 DPI.</summary>
    public static int GetBaseZoom(int dpi) => Math.Max(1, dpi / DpiPerZoomStep);

    /// <summary>Prvi put se otvara ispod glavnog prozora.</summary>
    public void ShowBelow(Form main)
    {
        ArgumentNullException.ThrowIfNull(main);

        if (!Visible && !IsHandleCreated)
        {
            Location = new Point(main.Left, main.Bottom);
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
            _listMenu.Dispose();
            _trackMenu.Dispose();
            _queueMenu.Dispose();
            _tabMenu.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        // Zatvaranje prozora ga samo sakriva (stanje liste ostaje); pravo zatvaranje dolazi sa glavnim prozorom.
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
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        graphics.ScaleTransform(_zoom, _zoom);

        var areas = Areas;
        var style = _skin.List;

        _skin.DrawWindowFrame(graphics, new Rectangle(Point.Empty, SkinClientSize));
        _skin.DrawWindowTitleBar(graphics, areas.TitleBar, Caption, _isActive);
        _skin.DrawButton(graphics, SkinButton.Close, areas.CloseButton, IsPressed(PlaylistWindowPart.CloseButton));

        _skin.DrawListText(graphics, _queueHeader, areas.QueueHeader, style.Text, ListTextAlignment.Left);
        _skin.DrawTextButton(graphics, areas.ClearQueueButton, ClearQueueText, IsPressed(PlaylistWindowPart.ClearQueueButton));

        _skin.DrawTextButton(graphics, areas.AddButton, AddText, IsPressed(PlaylistWindowPart.AddButton));
        _skin.DrawTextButton(graphics, areas.RemoveButton, RemoveText, IsPressed(PlaylistWindowPart.RemoveButton));
        _skin.DrawTextButton(graphics, areas.EnqueueButton, EnqueueText, IsPressed(PlaylistWindowPart.EnqueueButton));
        _skin.DrawTextButton(graphics, areas.ListMenuButton, ListMenuText, IsPressed(PlaylistWindowPart.ListMenuButton));
        _skin.DrawListText(graphics, _summary, areas.Summary, style.Text, ListTextAlignment.Right);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDown(e);

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        var part = PlaylistWindowLayout.HitTest(Areas, ToSkinPoint(e.Location));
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

        if (_pressed != PlaylistWindowPart.None)
        {
            _isPressedOver = PlaylistWindowLayout.HitTest(Areas, ToSkinPoint(e.Location)) == _pressed;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseUp(e);

        var released = _pressed;
        var isOver = released != PlaylistWindowPart.None
            && PlaylistWindowLayout.HitTest(Areas, ToSkinPoint(e.Location)) == released;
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

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmNcHitTest)
        {
            base.WndProc(ref m);
            if (m.Result == HtClient)
            {
                m.Result = GetHitTestResult(PointToClient(ToScreenPoint(m.LParam)));
            }

            return;
        }

        base.WndProc(ref m);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Alt | Keys.E:
                Hide();
                return true;
            case Keys.Control | Keys.Tab:
                CycleTab(1);
                return true;
            case Keys.Control | Keys.Shift | Keys.Tab:
                CycleTab(-1);
                return true;
            case Keys.Q when ActiveControl == _list:
                EnqueueSelected(playNext: false);
                return true;
            case Keys.Shift | Keys.Q when ActiveControl == _list:
                EnqueueSelected(playNext: true);
                return true;
        }

        return TransportKeys.TryHandle(_player, _settings, keyData) || base.ProcessCmdKey(ref msg, keyData);
    }

    private static Point ToScreenPoint(IntPtr lParam)
    {
        var value = lParam.ToInt64();
        return new Point(unchecked((short)(value & LowWordMask)), unchecked((short)((value >> HighWordShift) & LowWordMask)));
    }

    private Size SkinClientSize => new(Math.Max(1, ClientSize.Width / _zoom), Math.Max(1, ClientSize.Height / _zoom));

    private PlaylistWindowAreas Areas => PlaylistWindowLayout.Compute(SkinClientSize);

    private Point ToSkinPoint(Point client) => new(client.X / _zoom, client.Y / _zoom);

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

        return PlaylistWindowLayout.HitTest(Areas, ToSkinPoint(client)) == PlaylistWindowPart.TitleBar ? HtCaption : HtClient;
    }

    private void ApplyZoomSizes(Size skinSize)
    {
        var minimum = PlaylistWindowLayout.MinimumSize;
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
        _queue.Bounds = Scale(areas.Queue);
    }

    private Rectangle Scale(Rectangle skinBounds) =>
        new(skinBounds.X * _zoom, skinBounds.Y * _zoom, skinBounds.Width * _zoom, skinBounds.Height * _zoom);

    private void BuildMenus()
    {
        var newPlaylist = new ToolStripMenuItem("Nova plejlista");
        newPlaylist.Click += (_, _) => NewPlaylist();
        var rename = new ToolStripMenuItem("Preimenuj…");
        rename.Click += (_, _) => RenameSelectedPlaylist();
        _removePlaylistItem.Click += (_, _) => RemoveSelectedPlaylist();
        _moveLeftItem.Click += (_, _) => MoveSelectedPlaylist(-1);
        _moveRightItem.Click += (_, _) => MoveSelectedPlaylist(1);
        var load = new ToolStripMenuItem("Učitaj iz M3U…");
        load.Click += (_, _) => LoadPlaylists();
        _saveItem.Click += (_, _) => SavePlaylist();
        var clear = new ToolStripMenuItem("Isprazni plejlistu");
        clear.Click += (_, _) => ClearSelectedPlaylist();

        _listMenu.Items.AddRange(
        [
            newPlaylist, rename, _removePlaylistItem, new ToolStripSeparator(), _moveLeftItem, _moveRightItem,
            new ToolStripSeparator(), load, _saveItem, new ToolStripSeparator(), clear,
        ]);
        _listMenu.Opening += (_, _) => UpdateManagementItems();

        // Stavka može da bude samo u jednom meniju, pa kartica ima svoj skup sa istim ponašanjem.
        _tabMenu.Items.AddRange(
        [
            CreateItem("Preimenuj…", RenameSelectedPlaylist),
            CreateItem("Ukloni plejlistu", RemoveSelectedPlaylist, out var tabRemove),
            new ToolStripSeparator(),
            CreateItem("Pomeri ulevo (ranije u tranziciji)", () => MoveSelectedPlaylist(-1), out var tabLeft),
            CreateItem("Pomeri udesno (kasnije u tranziciji)", () => MoveSelectedPlaylist(1), out var tabRight),
            new ToolStripSeparator(),
            CreateItem("Sačuvaj kao M3U…", SavePlaylist),
            CreateItem("Isprazni plejlistu", ClearSelectedPlaylist),
        ]);
        _tabMenu.Opening += (_, _) =>
        {
            var index = SelectedIndex;
            tabRemove.Enabled = _playlists.Count > 1;
            tabLeft.Enabled = index > 0;
            tabRight.Enabled = index >= 0 && index < _playlists.Count - 1;
        };

        var play = new ToolStripMenuItem("Pusti") { ShortcutKeyDisplayString = "Enter" };
        play.Click += (_, _) =>
        {
            if (_list.SelectedTracks.Count > 0)
            {
                PlayFromList(_list.SelectedTracks[0]);
            }
        };
        var enqueue = new ToolStripMenuItem("Dodaj u red") { ShortcutKeyDisplayString = "Q" };
        enqueue.Click += (_, _) => EnqueueSelected(playNext: false);
        var playNext = new ToolStripMenuItem("Pusti sledeće") { ShortcutKeyDisplayString = "Shift+Q" };
        playNext.Click += (_, _) => EnqueueSelected(playNext: true);
        var remove = new ToolStripMenuItem("Ukloni iz plejliste") { ShortcutKeyDisplayString = "Delete" };
        remove.Click += (_, _) => RemoveSelected();
        var selectAll = new ToolStripMenuItem("Izaberi sve") { ShortcutKeyDisplayString = "Ctrl+A" };
        selectAll.Click += (_, _) => _list.SelectAll();
        _trackMenu.Items.AddRange([play, enqueue, playNext, new ToolStripSeparator(), remove, new ToolStripSeparator(), selectAll]);

        var queuePlay = new ToolStripMenuItem("Pusti") { ShortcutKeyDisplayString = "Enter" };
        queuePlay.Click += (_, _) =>
        {
            if (_queue.SelectedTracks.Count > 0)
            {
                _player.PlayTrack(_queue.SelectedTracks[0]);
            }
        };
        var queueRemove = new ToolStripMenuItem("Ukloni iz reda") { ShortcutKeyDisplayString = "Delete" };
        queueRemove.Click += (_, _) => RemoveSelectedFromQueue();
        var queueClear = new ToolStripMenuItem("Očisti red");
        queueClear.Click += (_, _) => _player.ClearQueue();
        var queueSelectAll = new ToolStripMenuItem("Izaberi sve") { ShortcutKeyDisplayString = "Ctrl+A" };
        queueSelectAll.Click += (_, _) => _queue.SelectAll();
        _queueMenu.Items.AddRange([queuePlay, queueRemove, queueClear, new ToolStripSeparator(), queueSelectAll]);
    }

    private static ToolStripMenuItem CreateItem(string text, Action action) => CreateItem(text, action, out _);

    private static ToolStripMenuItem CreateItem(string text, Action action, out ToolStripMenuItem item)
    {
        item = new ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    private int SelectedIndex => _tabs.SelectedId is { } id ? _playlists.IndexOf(id) : PlaylistSet.NotFoundIndex;

    private Playlist? SelectedPlaylist =>
        _tabs.SelectedId is { } id && _playlists.TryGet(id, out var playlist) ? playlist : null;

    private void UpdateManagementItems()
    {
        var index = SelectedIndex;
        _removePlaylistItem.Enabled = _playlists.Count > 1;
        _moveLeftItem.Enabled = index > 0;
        _moveRightItem.Enabled = index >= 0 && index < _playlists.Count - 1;
        _saveItem.Enabled = index >= 0;
    }

    private void Activate(PlaylistWindowPart part)
    {
        switch (part)
        {
            case PlaylistWindowPart.CloseButton:
                Hide();
                break;
            case PlaylistWindowPart.AddButton:
                _adder.Add(this);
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
            case PlaylistWindowPart.ClearQueueButton:
                _player.ClearQueue();
                break;
        }
    }

    private void OnPlayerStateChanged(object? sender, EventArgs e) => RefreshView();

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
            tabs.Add(new PlaylistTab(
                _playlists[i].Id,
                string.Format(CultureInfo.CurrentCulture, TabTextFormat, i + 1, _playlists[i].Name)));
        }

        var selected = ChooseSelected();
        _tabs.SetTabs(tabs, selected);
        _pendingSelect = null;

        if (selected is { } id && _playlists.TryGet(id, out var playlist))
        {
            _lastIndex = _playlists.IndexOf(id);
            if (_displayedId != id)
            {
                _displayedId = id;
                _list.ShowNewList(playlist.Tracks);
            }
            else
            {
                _list.SetItems(playlist.Tracks);
            }
        }
        else
        {
            _displayedId = null;
            _list.ShowNewList(ImmutableArray<Track>.Empty);
        }

        _queue.SetItems(snapshot.Queue.Tracks);

        var currentId = snapshot.Track?.Id;
        _list.SetCurrent(currentId);
        _queue.SetCurrent(currentId);
        UpdateTexts();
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

    private void UpdateTexts()
    {
        var summary = PlaylistSummary.Format(_list.Items, _list.SelectedTracks);
        var queueHeader = string.Format(CultureInfo.CurrentCulture, QueueHeaderFormat, _queue.ItemCount);
        if (summary != _summary || queueHeader != _queueHeader)
        {
            _summary = summary;
            _queueHeader = queueHeader;
            Invalidate();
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

    private void RemoveSelected()
    {
        var ids = _list.SelectedIds;
        if (ids.Count > 0 && _tabs.SelectedId is { } id)
        {
            _player.RemoveTracks(id, ids);
        }
    }

    private void RemoveSelectedFromQueue()
    {
        foreach (var id in _queue.SelectedIds)
        {
            _player.RemoveFromQueue(id);
        }
    }

    // "Pusti sledeće" ubacuje na početak, pa se ide unazad da izabrane ostanu u istom redosledu.
    private void EnqueueSelected(bool playNext)
    {
        var tracks = _list.SelectedTracks;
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
    }

    private void OnListMoveRequested(object? sender, TracksMoveEventArgs e)
    {
        if (_tabs.SelectedId is { } id)
        {
            _player.MoveTracks(id, e.TrackIds, e.InsertIndex);
        }
    }

    private void NewPlaylist()
    {
        var playlist = Playlist.Create(string.Format(CultureInfo.CurrentCulture, NewNameFormat, DefaultPlaylistName, _playlists.Count + 1));
        _pendingSelect = playlist.Id;
        _player.AddPlaylist(playlist);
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
        if (!_playlists.TryGet(id, out var playlist))
        {
            return;
        }

        if (TextPrompt.Ask(this, RenameTitle, RenameLabel, playlist.Name) is { } name)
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

        // Plejlista sa pesmama se uklanja tek posle potvrde; prazna odmah.
        if (!playlist.IsEmpty)
        {
            var message = string.Format(CultureInfo.CurrentCulture, RemoveConfirmFormat, playlist.Name, playlist.Count);
            if (MessageBox.Show(this, message, ProductTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }
        }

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
