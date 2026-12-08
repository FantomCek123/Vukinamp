using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using VukinamP.Core.Media;
using VukinamP.Core.Settings;
using VukinamP.Sources.FileSearch;
using VukinamP.Sources.Settings;
using VukinamP.UI.Errors;
using VukinamP.UI.Shell;
using VukinamP.UI.Windows;
using VukinamP.Video.Subtitles;

namespace VukinamP.UI.SearchWindow;

/// <summary>
/// Prozor "Search": pretraga fajlova na celom računaru u stilu programa Everything (voidtools). Od Everything-ovog
/// prozora ostali su samo meni "Search" (prekidači i filteri), polje za pretragu, lista rezultata sa kolonama Name,
/// Path, Size i Date Modified i statusna traka. Podrazumevani filter je Audio.
/// </summary>
/// <remarks>
/// <para>
/// Rezultati stižu od <see cref="IFileSearchProvider"/>-a (Everything kad radi, inače sopstveni indeks) dok se kuca.
/// Lista je virtuelna: traži samo stranice koje se vide.
/// </para>
/// <para>
/// Enter ili dvoklik puštaju izabrane pesme (dodaju se u izabranu plejlistu, prva odmah svira; folder daje pesme koje
/// su direktno u njemu); fajl koji plejer ne pušta otvara se svojim programom, kao u Everything-u. Desni klik nudi i
/// dodavanje u plejlistu ili queue, otvaranje, folder u Exploreru i kopiranje putanje. Izabrani fajlovi se mogu
/// prevući u plejlistu, glavni prozor ili Explorer. Prozor nikad ne briše ni ne menja fajlove.
/// </para>
/// <para>
/// Kad se rezultati promene (nov indeks, Everything ponovo u fokusu), lista se osvežava samo ako ništa nije izabrano,
/// da se redovi ne pomeraju dok korisnik bira; inače se osvežava čim se izbor skloni.
/// </para>
/// </remarks>
public sealed class SearchForm : Form
{
    /// <summary>Koliko rezultata lista traži odjednom.</summary>
    public const int PageSize = 256;

    /// <summary>Najviše izabranih stavki za jednu radnju (pustiti, dodati).</summary>
    public const int MaxActionItems = 100_000;

    private const int MaxCachedPages = 64;

    /// <summary>Najviše stavki koje se prikažu iz jednog otvorenog foldera.</summary>
    private const int MaxFolderItems = 10_000;

    // Okvir oko otvorenog foldera i providnost boje pozadine njegovog sadržaja (od boje izbora).
    private const int BorderWidth = 2;
    private const int OpenBackAlpha = 40;
    private const int BulkPageSize = 4096;
    private const int MaxOpenItems = 10;
    private const int MaxSizedSelection = 1000;
    private const int StatusIntervalMilliseconds = 500;

    // Mere u pikselima na 96 DPI.
    private const int LogicalDpi = 96;
    private const int ClientWidth = 980;
    private const int ClientHeight = 600;
    private const int MinimumClientWidth = 420;
    private const int MinimumClientHeight = 240;
    private const int SearchPadding = 2;
    private const int NameColumnWidth = 320;
    private const int PathColumnWidth = 400;
    private const int SizeColumnWidth = 90;
    private const int DateColumnWidth = 140;

    private const string SearchMenuText = "&Search";
    private const string MatchCaseText = "Match Case";
    private const string MatchWholeWordText = "Match Whole Word";
    private const string MatchPathText = "Match Path";
    private const string MatchDiacriticsText = "Match Diacritics";
    private const string EnableRegexText = "Enable Regex";
    private const string PlayText = "Play";
    private const string AddToPlaylistText = "Add to playlist";
    private const string EnqueueText = "Add to queue";
    private const string OpenText = "Open";
    private const string OpenPathText = "Open path";
    private const string CopyPathText = "Copy full path";
    private const string NameColumnText = "Name";
    private const string PathColumnText = "Path";
    private const string SizeColumnText = "Size";
    private const string DateColumnText = "Date Modified";
    private const string ParentPrefix = "parent:\"";
    private const string Quote = "\"";
    private const char PathSeparator = '\\';
    private static readonly CompositeFormat TooManyFormat = CompositeFormat.Parse("Select at most {0:N0} items.");

    /// <summary>Prozor ponovo u fokusu: sopstveni indeks stariji od ovoga se čita ponovo.</summary>
    private static readonly TimeSpan ActivationRefreshAge = TimeSpan.FromMinutes(1);

    private readonly IFileSearchProvider _provider;
    private readonly ISettings _settings;
    private readonly SearchActions _actions;
    private readonly MenuStrip _menu;
    private readonly ToolStripMenuItem _matchCaseItem;
    private readonly ToolStripMenuItem _matchWholeWordItem;
    private readonly ToolStripMenuItem _matchPathItem;
    private readonly ToolStripMenuItem _matchDiacriticsItem;
    private readonly ToolStripMenuItem _regexItem;
    private readonly Dictionary<FileSearchFilter, ToolStripMenuItem> _filterItems = [];
    private readonly TextBox _searchBox;
    private readonly SearchResultList _list;
    private readonly ToolStripStatusLabel _countLabel;
    private readonly ToolStripStatusLabel _stateLabel;
    private readonly ToolStripStatusLabel _filterLabel;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _playItem;
    private readonly ToolStripMenuItem _addItem;
    private readonly ToolStripMenuItem _enqueueItem;
    private readonly Font _boldFont;
    private readonly ShellIcons _icons;
    private readonly Icon _icon;
    private readonly System.Windows.Forms.Timer _statusTimer;
    private readonly SearchPageCache<ListViewItem> _cache = new(PageSize, MaxCachedPages);
    private readonly SearchRowMap _rows = new();
    private readonly Color _openBackColor = Blend(SystemColors.Highlight, SystemColors.Window, OpenBackAlpha);
    private int _baseTotal;

    private FileSearchFilter? _filter;
    private FileSearchSort _sort = FileSearchSort.Default;
    private FileSearchQuery? _query;
    private CancellationTokenSource _queryStop = new();
    private int _generation;
    private bool _scrollToTop;
    private string? _error;
    private FileSearchStatus? _status;
    private long _lastVersion;
    private bool _isRefreshPending;
    private bool _isPositioned;
    private bool _isDisposeStarted;

    public SearchForm(IFileSearchProvider provider, ISettings settings, SearchActions actions)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(actions);

        _provider = provider;
        _settings = settings;
        _actions = actions;

        SuspendLayout();
        Text = SearchText.WindowTitle;
        _icon = AppIcon.Load();
        Icon = _icon;
        FormBorderStyle = FormBorderStyle.Sizable;

        // Samostalan prozor sa svojim dugmetom na traci zadataka (prijava korisnika posle koraka 34): da pripada glavnom,
        // Windows bi ga uvek držao iznad glavnog prozora, pa klik na glavni ne bi mogao da ga podigne ispred pretrage.
        MinimizeBox = true;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(ToDevice(ClientWidth), ToDevice(ClientHeight));

        // Meni: od Everything-ovih menija ostaje samo "Search".
        _matchCaseItem = CreateToggle(MatchCaseText, Keys.Control | Keys.I, SearchMatchCaseSetting.Instance);
        _matchWholeWordItem = CreateToggle(MatchWholeWordText, Keys.Control | Keys.B, SearchMatchWholeWordSetting.Instance);
        _matchPathItem = CreateToggle(MatchPathText, Keys.Control | Keys.U, SearchMatchPathSetting.Instance);
        _matchDiacriticsItem = CreateToggle(MatchDiacriticsText, Keys.Control | Keys.M, SearchMatchDiacriticsSetting.Instance);
        _regexItem = CreateToggle(EnableRegexText, Keys.Control | Keys.R, SearchRegexSetting.Instance);
        var searchMenu = new ToolStripMenuItem(SearchMenuText);
        searchMenu.DropDownItems.AddRange(
        [
            _matchCaseItem, _matchWholeWordItem, _matchPathItem, _matchDiacriticsItem, new ToolStripSeparator(), _regexItem,
            new ToolStripSeparator(),
        ]);
        foreach (var filter in FileSearchFilters.All)
        {
            var item = new ToolStripMenuItem(FileSearchFilters.GetDisplayName(filter));
            item.Click += (_, _) => SelectFilter(filter);
            _filterItems[filter] = item;
            searchMenu.DropDownItems.Add(item);
        }

        _menu = new MenuStrip { Dock = DockStyle.Top };
        _menu.Items.Add(searchMenu);
        MainMenuStrip = _menu;

        _searchBox = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
        _searchBox.TextChanged += (_, _) => RunQuery();
        var searchPanel = new Panel
        {
            Dock = DockStyle.Top,
            Padding = new Padding(ToDevice(SearchPadding)),
            Height = _searchBox.PreferredHeight + (2 * ToDevice(SearchPadding)),
        };
        searchPanel.Controls.Add(_searchBox);

        _icons = new ShellIcons(SystemInformation.SmallIconSize);
        _list = new SearchResultList { Dock = DockStyle.Fill, SmallImageList = _icons.Images };
        _list.Columns.AddRange(
        [
            new ColumnHeader { Text = NameColumnText, Width = ToDevice(NameColumnWidth) },
            new ColumnHeader { Text = PathColumnText, Width = ToDevice(PathColumnWidth) },
            new ColumnHeader { Text = SizeColumnText, Width = ToDevice(SizeColumnWidth), TextAlign = HorizontalAlignment.Right },
            new ColumnHeader { Text = DateColumnText, Width = ToDevice(DateColumnWidth) },
        ]);
        _list.SetSortIndicator((int)_sort.Column, _sort.Descending);
        _list.RetrieveVirtualItem += OnRetrieveVirtualItem;
        _list.CacheVirtualItems += (_, e) => RequestRange(e.StartIndex, e.EndIndex);
        _list.ColumnClick += (_, e) => ChangeSort((FileSearchSortColumn)e.Column);
        _list.ItemActivate += (_, _) => ActivateSelection();
        // Vučenje sa reda koji nije izabran bira redove mišem (pa van prozora prevlači izabrano); sa izabranog odmah prevlači.
        _list.ItemDrag += (_, _) =>
        {
            if (!_list.TryStartSweep())
            {
                DragSelection();
            }
        };
        _list.SweepLeftWindow += (_, _) => DragSelection();
        _list.SelectedIndexChanged += (_, _) => OnSelectionChanged();
        _list.VirtualItemsSelectionRangeChanged += (_, _) => OnSelectionChanged();
        _list.OverlayPaint += OnOverlayPaint;

        _countLabel = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _stateLabel = new ToolStripStatusLabel();
        _filterLabel = new ToolStripStatusLabel();
        var statusStrip = new StatusStrip();
        statusStrip.Items.AddRange([_countLabel, _stateLabel, _filterLabel]);

        _boldFont = new Font(Font, FontStyle.Bold);
        _playItem = new ToolStripMenuItem(PlayText) { Font = _boldFont, ShortcutKeyDisplayString = "Enter" };
        _playItem.Click += (_, _) => PlaySelection();
        _addItem = new ToolStripMenuItem(AddToPlaylistText);
        _addItem.Click += (_, _) => AddSelection();
        _enqueueItem = new ToolStripMenuItem(EnqueueText) { ShortcutKeyDisplayString = "Q" };
        _enqueueItem.Click += (_, _) => EnqueueSelection();
        var open = new ToolStripMenuItem(OpenText);
        open.Click += (_, _) => OpenSelection();
        var openPath = new ToolStripMenuItem(OpenPathText) { ShortcutKeyDisplayString = "Ctrl+Enter" };
        openPath.Click += (_, _) => OpenSelectedPath();
        var copyPath = new ToolStripMenuItem(CopyPathText);
        copyPath.Click += (_, _) => CopySelectedPaths();
        _contextMenu = new ContextMenuStrip();
        _contextMenu.Items.AddRange([_playItem, _addItem, _enqueueItem, new ToolStripSeparator(), open, openPath, copyPath]);
        _contextMenu.Opening += (_, e) => e.Cancel = !PrepareContextMenu();
        _list.ContextMenuStrip = _contextMenu;

        // Redosled dodavanja određuje raspored: lista zauzima ostatak, iznad nje polje, iznad polja meni.
        Controls.Add(_list);
        Controls.Add(searchPanel);
        Controls.Add(statusStrip);
        Controls.Add(_menu);
        MinimumSize = SizeFromClientSize(new Size(ToDevice(MinimumClientWidth), ToDevice(MinimumClientHeight)));
        ResumeLayout();

        _statusTimer = new System.Windows.Forms.Timer { Interval = StatusIntervalMilliseconds };
        _statusTimer.Tick += (_, _) => PollStatus();
        _settings.Changed += OnSettingsChanged;
        UpdateMenuChecks();
    }

    /// <summary>Tekst pretrage (za testove i prečice).</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SearchTextValue
    {
        get => _searchBox.Text;
        set => _searchBox.Text = value;
    }

    /// <summary>Izabrani filter; null dok prozor nije otvoren prvi put (tada se uzima podrazumevani iz podešavanja).</summary>
    public FileSearchFilter? Filter => _filter;

    /// <summary>Trenutni redosled.</summary>
    public FileSearchSort Sort => _sort;

    /// <summary>Broj redova u listi (ukupan broj pogodaka).</summary>
    public int ResultCount => _list.VirtualListSize;

    /// <summary>Tekst levo u statusnoj traci ("16,210 objects").</summary>
    public string StatusText => _countLabel.Text ?? string.Empty;

    /// <summary>Položaj i veličina za sesiju (bez uvećanja preko celog ekrana); null dok prozor nije otvoren ni vraćen.</summary>
    public Rectangle? SavedBounds => _isPositioned ? (WindowState == FormWindowState.Normal ? Bounds : RestoreBounds) : null;

    /// <summary>Zapamćen položaj i veličina (položaj je već proveren da se vidi).</summary>
    public void RestoreLayout(Point? location, Size? size)
    {
        if (size is { } restoredSize)
        {
            Size = new Size(Math.Max(restoredSize.Width, MinimumSize.Width), Math.Max(restoredSize.Height, MinimumSize.Height));
            _isPositioned = true;
        }

        if (location is { } restoredLocation)
        {
            Location = restoredLocation;
            _isPositioned = true;
        }
    }

    /// <summary>
    /// Prikazuje prozor (prvi put centriran iznad <paramref name="owner"/>-a, ali mu ne pripada), sa fokusom u polju za
    /// pretragu.
    /// </summary>
    public void Open(Form owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (!Visible)
        {
            if (!_isPositioned)
            {
                Location = DialogPlacement.CenterOver(owner, Size);
                _isPositioned = true;
            }

            // Svako otvaranje kreće od filtera Everything (odluka korisnika); vraćanje posle minimizovanja glavnog
            // prozora ne ide ovuda, pa tada izabran filter ostaje.
            _filter = FileSearchFilter.Everything;

            // Bez vlasnika: glavni prozor i plejlista mogu da budu ispred pretrage (klik na njih ih podiže zajedno).
            Show();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        Activate();
        FocusSearchBox();
    }

    /// <summary>Bira filter kao stavka menija "Search".</summary>
    public void SelectFilter(FileSearchFilter filter)
    {
        _filter = filter;
        UpdateMenuChecks();
        RunQuery();
    }

    /// <summary>Menja redosled kao klik na zaglavlje kolone: ista kolona okreće smer; veličina i datum počinju od najvećeg.</summary>
    public void ChangeSort(FileSearchSortColumn column)
    {
        _sort = _sort.Column == column
            ? _sort with { Descending = !_sort.Descending }
            : new FileSearchSort(column, Descending: column is FileSearchSortColumn.Size or FileSearchSortColumn.DateModified);
        _list.SetSortIndicator((int)column, _sort.Descending);
        RunQuery();
    }

    /// <summary>Bira redove (za testove i prečice).</summary>
    public void SelectRows(params int[] indices)
    {
        ArgumentNullException.ThrowIfNull(indices);

        _list.SelectedIndices.Clear();
        foreach (var index in indices)
        {
            _list.SelectedIndices.Add(index);
        }
    }

    /// <summary>
    /// Enter ili dvoklik: jedan izabran folder (ili disk) se otvara na mestu, a ponovo se zatvara (ostali rezultati
    /// ostaju; sadržaj je uvučen ispod foldera i uokviren); inače se izabrano pušta, a fajl koji plejer ne pušta
    /// otvara se svojim programom.
    /// </summary>
    public async void ActivateSelection()
    {
        if (_list.SelectedIndices.Count == 1 && TryGetItem(_list.SelectedIndices[0], out var only) && only.IsFolder)
        {
            await ToggleFolderAsync(_list.SelectedIndices[0]);
            return;
        }

        var items = await GetSelectionAsync();
        if (items is null || items.Count == 0)
        {
            return;
        }

        var playable = GetPlayablePaths(items);
        if (playable.Count > 0)
        {
            _actions.Play(this, playable);
            return;
        }

        var focused = _list.FocusedItem?.Tag as FileSearchItem;
        var target = (focused is not null && items.Contains(focused) ? focused : items[0]).FullPath;

        // Fajl titlova ide videu koji svira (zahtev korisnika posle koraka 34).
        if (SubtitleFile.IsSubtitleFile(target) && _actions.LoadSubtitles?.Invoke(target) == true)
        {
            return;
        }

        ShellActions.Open(this, target);
    }

    /// <summary>Da li je red liste otvoren folder (sadržaj se vidi ispod njega).</summary>
    public bool IsFolderOpen(int displayIndex)
    {
        var row = _rows.Resolve(displayIndex);
        return row.Child is { } child ? child.IsExpanded : _rows.IsExpanded(row.BaseIndex);
    }

    /// <summary>Stavka u redu liste, ako je stigla (osnovni rezultat ili sadržaj otvorenog foldera).</summary>
    public bool TryGetItem(int displayIndex, [NotNullWhen(true)] out FileSearchItem? item)
    {
        item = null;
        if (displayIndex < 0 || displayIndex >= _list.VirtualListSize)
        {
            return false;
        }

        var row = _rows.Resolve(displayIndex);
        if (row.Child is { } child)
        {
            item = child.Item;
            return true;
        }

        if (_cache.TryGet(row.BaseIndex, out var view) && view.Tag is FileSearchItem found)
        {
            item = found;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Otvara folder u redu <paramref name="displayIndex"/> na mestu (sadržaj se traži funkcijom <c>parent:</c>, sa
    /// svim vrstama fajlova, po imenu), ili ga zatvara ako je otvoren.
    /// </summary>
    public async Task ToggleFolderAsync(int displayIndex)
    {
        if (!TryGetItem(displayIndex, out var folder) || !folder.IsFolder)
        {
            return;
        }

        var row = _rows.Resolve(displayIndex);
        if (IsFolderOpen(displayIndex))
        {
            if (row.Child is { } openChild)
            {
                _rows.Collapse(openChild);
            }
            else
            {
                _rows.Collapse(row.BaseIndex);
            }

            ApplyRowCount();
            return;
        }

        var generation = _generation;
        var query = new FileSearchQuery(ParentPrefix + folder.FullPath.TrimEnd(PathSeparator) + Quote, FileSearchFilter.Everything, default, FileSearchSort.Default);
        FileSearchPage page;
        try
        {
            page = await _provider.SearchAsync(query, 0, MaxFolderItems, _queryStop.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (FileSearchUnavailableException)
        {
            return;
        }

        if (IsDisposed || generation != _generation)
        {
            return;
        }

        if (row.Child is { } child)
        {
            _rows.Expand(child, page.Items);
        }
        else
        {
            _rows.Expand(row.BaseIndex, page.Items);
        }

        ApplyRowCount();
    }

    // Broj redova se menja kad se folder otvori ili zatvori; izabran ostaje red foldera (sadržaj ide ispod njega).
    private void ApplyRowCount()
    {
        _list.VirtualListSize = _rows.GetDisplayCount(_baseTotal);
        _list.Invalidate();
        if (!_rows.HasExpansions && _isRefreshPending && _list.SelectedIndices.Count == 0)
        {
            RefreshResults();
        }
    }

    private ListViewItem CreateChildItem(SearchChildRow row)
    {
        if (row.View is ListViewItem cached)
        {
            return cached;
        }

        var item = CreateListItem(row.Item);
        item.IndentCount = row.Depth;
        item.BackColor = _openBackColor;
        row.View = item;
        return item;
    }

    // Okvir oko otvorenog foldera i njegovog sadržaja, preko redova koje je nacrtao Windows.
    private void OnOverlayPaint(object? sender, PaintEventArgs e)
    {
        if (!_rows.HasExpansions || _list.VirtualListSize == 0)
        {
            return;
        }

        var rowsTop = _list.RowsTop;
        var width = Math.Min(_list.ClientSize.Width, _list.Columns.Cast<ColumnHeader>().Sum(column => column.Width)) - 1;
        e.Graphics.SetClip(Rectangle.FromLTRB(0, rowsTop, _list.ClientSize.Width, _list.ClientSize.Height));
        using var pen = new Pen(SystemColors.Highlight, BorderWidth) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset };
        foreach (var (first, last) in _rows.GetGroups())
        {
            var top = _list.GetItemRect(first).Top;
            var bottom = _list.GetItemRect(Math.Min(last, _list.VirtualListSize - 1)).Bottom;
            if (bottom >= rowsTop && top <= _list.ClientSize.Height)
            {
                e.Graphics.DrawRectangle(pen, 0, top, Math.Max(1, width), Math.Max(1, bottom - top - 1));
            }
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);

        // Prozor se sakriva i kad se glavni minimizuje; sopstveni indeks se tada posle nekog vremena oslobađa.
        if (Disposing || IsDisposed)
        {
            return;
        }

        if (Visible)
        {
            _filter ??= FileSearchFilter.Everything;
            UpdateMenuChecks();
            _provider.Activate();
            _status = _provider.GetStatus();
            _lastVersion = _status.Version;
            _statusTimer.Start();
            RunQuery(force: true, scrollToTop: false);
        }
        else
        {
            _statusTimer.Stop();
            _queryStop.Cancel();
            _provider.Deactivate();
        }
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _provider.Refresh(ActivationRefreshAge);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnFormClosing(e);

        // Krstić i Esc samo sakrivaju prozor (tekst i rezultati ostaju); gasi se sa glavnim.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var inList = _list.Focused;
        var inSearchBox = _searchBox.Focused;
        switch (keyData)
        {
            case Keys.Escape:
                Hide();
                return true;
            case Keys.Control | Keys.F:
            case Keys.F3:
                FocusSearchBox();
                return true;
            case Keys.F5:
                _provider.Refresh(TimeSpan.Zero);
                return true;
            case Keys.Enter when inList:
                ActivateSelection();
                return true;
            case Keys.Control | Keys.Enter when inList:
                OpenSelectedPath();
                return true;
            case Keys.Enter when inSearchBox:
                ActivateFromSearchBox();
                return true;
            case Keys.Down when inSearchBox:
            case Keys.PageDown when inSearchBox:
                MoveToList();
                return true;
            case Keys.Q when inList:
                EnqueueSelection();
                return true;
            case Keys.Control | Keys.C when inList:
                CopySelectedFiles();
                return true;
            case Keys.Control | Keys.A when inList:
                SelectAllInFocusedFolder();
                return true;
            case Keys.Space when inList && _actions.TogglePause is { } togglePause:
                togglePause();
                return true;
            default:
                return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    protected override void Dispose(bool disposing)
    {
        // Glavni prozor se pri izlazu zatvara dvaput (zatvaranje, pa using), pa i ovaj dobija dva poziva.
        if (_isDisposeStarted)
        {
            base.Dispose(disposing);
            return;
        }

        _isDisposeStarted = true;
        if (disposing)
        {
            _settings.Changed -= OnSettingsChanged;
            _statusTimer.Stop();
            _queryStop.Cancel();

            // Zatvaranje otvorenog prozora ne javlja promenu vidljivosti, pa se pretraga ovde pušta.
            if (Visible)
            {
                _provider.Deactivate();
            }
        }

        // Prozor se sakriva tek ovde (OnVisibleChanged), pa ono što on koristi se zatvara posle.
        base.Dispose(disposing);

        if (disposing)
        {
            _statusTimer.Dispose();
            _queryStop.Dispose();
            _contextMenu.Dispose();
            _boldFont.Dispose();
            _icons.Dispose();
            _icon.Dispose();
        }
    }

    private static List<string> GetPlayablePaths(IEnumerable<FileSearchItem> items) =>
        [.. items.Where(IsPlayable).Select(item => item.FullPath)];

    // Folder daje pesme koje su direktno u njemu; disk se ne pušta (otvara se u Exploreru).
    private static bool IsPlayable(FileSearchItem item) =>
        item.IsFolder ? !item.IsDrive : AudioFileTypes.IsSupported(item.Name);

    private static ListViewItem CreatePlaceholder() => new([string.Empty, string.Empty, string.Empty, string.Empty]);

    private int ToDevice(int logical) => logical * DeviceDpi / LogicalDpi;

    private ToolStripMenuItem CreateToggle(string text, Keys keys, ISettingDefinition<bool> setting)
    {
        var item = new ToolStripMenuItem(text) { ShortcutKeys = keys };
        item.Click += (_, _) => _settings.Set(setting, !_settings.GetValue(setting));
        return item;
    }

    private void UpdateMenuChecks()
    {
        var options = _settings.GetFileSearchOptions();
        _matchCaseItem.Checked = options.MatchCase;
        _matchWholeWordItem.Checked = options.MatchWholeWord;
        _matchPathItem.Checked = options.MatchPath;
        _matchDiacriticsItem.Checked = options.MatchDiacritics;
        _regexItem.Checked = options.Regex;
        foreach (var (filter, item) in _filterItems)
        {
            item.Checked = filter == _filter;
        }

        _filterLabel.Text = _filter is { } current ? SearchText.FormatFilter(current) : string.Empty;
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (!SearchSettings.All.Any(e.Affects) || IsDisposed || !IsHandleCreated)
        {
            return;
        }

        BeginInvoke(() =>
        {
            if (!IsDisposed)
            {
                UpdateMenuChecks();
                RunQuery(force: e.Affects(SearchUseEverythingSetting.Instance));
            }
        });
    }

    private void FocusSearchBox()
    {
        _searchBox.Focus();
        _searchBox.SelectAll();
    }

    private void MoveToList()
    {
        _list.Focus();
        if (_list.SelectedIndices.Count == 0 && _list.VirtualListSize > 0)
        {
            _list.SelectedIndices.Add(0);
            _list.FocusedItem = _list.Items[0];
        }
    }

    // Enter u polju za pretragu pušta izabrano, a kad ništa nije izabrano, prvi rezultat.
    private void ActivateFromSearchBox()
    {
        if (_list.VirtualListSize == 0)
        {
            return;
        }

        if (_list.SelectedIndices.Count == 0)
        {
            _list.SelectedIndices.Add(0);
        }

        ActivateSelection();
    }

    // Nova pretraga (tekst, filter, prekidači, redosled): lista se puni ispočetka i vraća na vrh.
    private void RunQuery(bool force = false, bool scrollToTop = true)
    {
        if (_filter is not { } filter || !Visible)
        {
            return;
        }

        var query = new FileSearchQuery(_searchBox.Text, filter, _settings.GetFileSearchOptions(), _sort);
        if (!force && query == _query)
        {
            return;
        }

        _queryStop.Cancel();
        _queryStop.Dispose();
        _queryStop = new CancellationTokenSource();
        _query = query;
        _generation++;
        _cache.Clear();
        _rows.Clear();
        _isRefreshPending = false;
        _scrollToTop = scrollToTop;
        Text = SearchText.FormatTitle(query.Text);
        RequestPage(0, isFirst: true);
    }

    private void RequestRange(int first, int last)
    {
        if (first < 0 || last < first)
        {
            return;
        }

        // Redovi liste se preslikavaju na osnovne rezultate (sadržaj otvorenih foldera je već tu).
        var firstPage = _cache.GetPage(Math.Max(0, _rows.Resolve(first).PageIndex));
        var lastPage = _cache.GetPage(Math.Max(0, _rows.Resolve(last).PageIndex));
        for (var page = firstPage; page <= lastPage; page++)
        {
            RequestPage(page, isFirst: false);
        }
    }

    private async void RequestPage(int page, bool isFirst)
    {
        if (_query is not { } query || !_cache.NeedsRequest(page))
        {
            return;
        }

        var generation = _generation;
        _cache.MarkPending(page);
        FileSearchPage result;
        try
        {
            result = await _provider.SearchAsync(query, page * PageSize, PageSize, _queryStop.Token);
        }
        catch (OperationCanceledException)
        {
            ForgetPage(page, generation);
            return;
        }
        catch (FileSearchUnavailableException)
        {
            ForgetPage(page, generation);
            return;
        }

        if (IsDisposed || generation != _generation)
        {
            return;
        }

        ApplyPage(page, result, isFirst);
    }

    private void ForgetPage(int page, int generation)
    {
        if (generation == _generation)
        {
            _cache.Forget(page);
        }
    }

    private void ApplyPage(int page, FileSearchPage result, bool isFirst)
    {
        if (isFirst)
        {
            _error = result.Error;
        }

        _cache.Store(page, [.. result.Items.Select(CreateListItem)]);
        if (isFirst || result.TotalCount != _baseTotal)
        {
            if (isFirst && _scrollToTop)
            {
                _list.SelectedIndices.Clear();
            }

            // Lista sama čuva prvi vidljivi red pri promeni broja redova; nova pretraga počinje od vrha.
            _baseTotal = result.TotalCount;
            _list.VirtualListSize = _rows.GetDisplayCount(_baseTotal);
            if (isFirst && _scrollToTop && result.TotalCount > 0)
            {
                _list.EnsureVisible(0);
            }

            _list.Invalidate();
        }
        else
        {
            var first = _rows.ToDisplayIndex(page * PageSize);
            var last = Math.Min(_list.VirtualListSize, _rows.ToDisplayIndex((page * PageSize) + result.Items.Count - 1) + 1) - 1;
            if (last >= first)
            {
                _list.RedrawItems(first, last, invalidateOnly: true);
            }
        }

        UpdateStatus();
    }

    private ListViewItem CreateListItem(FileSearchItem item) =>
        new(
            [item.Name, item.DirectoryPath, SearchText.FormatSize(item.Size), SearchText.FormatDate(item.ModifiedUtc)],
            _icons.GetIndex(item))
        {
            Tag = item,
        };

    private void OnRetrieveVirtualItem(object? sender, RetrieveVirtualItemEventArgs e)
    {
        var row = _rows.Resolve(e.ItemIndex);
        if (row.Child is { } child)
        {
            e.Item = CreateChildItem(child);
            return;
        }

        if (_cache.TryGet(row.BaseIndex, out var item))
        {
            // Otvoren folder je istaknut kao i njegov sadržaj (nov red, da zapamćen ostane običan; Clone u virtuelnoj
            // listi ponovo traži isti red i ide u krug).
            if (row.AnchorIndex >= 0 && item.Tag is FileSearchItem folder)
            {
                var open = CreateListItem(folder);
                open.BackColor = _openBackColor;
                e.Item = open;
                return;
            }

            e.Item = item;
            return;
        }

        e.Item = CreatePlaceholder();
        RequestPage(_cache.GetPage(row.BaseIndex), isFirst: false);
    }

    private static Color Blend(Color top, Color bottom, int alpha) => Color.FromArgb(
        ((top.R * alpha) + (bottom.R * (255 - alpha))) / 255,
        ((top.G * alpha) + (bottom.G * (255 - alpha))) / 255,
        ((top.B * alpha) + (bottom.B * (255 - alpha))) / 255);

    private void PollStatus()
    {
        if (IsDisposed || !Visible)
        {
            return;
        }

        _status = _provider.GetStatus();
        if (_status.Version != _lastVersion)
        {
            _lastVersion = _status.Version;
            RefreshResults();
        }

        UpdateStatus();
    }

    // Rezultati iste pretrage su se promenili: osvežava se bez pomeranja, ali ne dok je nešto izabrano ili otvoren
    // folder (redovi bi se pomerili ispod korisnika).
    private void RefreshResults()
    {
        if (_list.SelectedIndices.Count > 0 || _rows.HasExpansions)
        {
            _isRefreshPending = true;
            return;
        }

        _provider.InvalidateResults();
        RunQuery(force: true, scrollToTop: false);
    }

    // Ctrl+A: kad je fokus u otvorenom folderu (ili na njemu), bira se samo sadržaj tog foldera; inače sve.
    private void SelectAllInFocusedFolder()
    {
        var focusedIndex = _list.FocusedItem?.Index ?? -1;
        var scope = focusedIndex >= 0 ? _rows.GetFolderScope(focusedIndex) : null;
        if (scope is null)
        {
            _list.SelectAllItems();
        }
        else if (scope.Count > 0)
        {
            _list.SelectOnly(scope);
        }

        OnSelectionChanged();
    }

    private void OnSelectionChanged()
    {
        if (_isRefreshPending && _list.SelectedIndices.Count == 0)
        {
            RefreshResults();
        }

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var selected = _list.SelectedIndices.Count;
        string count;
        if (_error is not null)
        {
            count = _error;
        }
        else if (selected > 0)
        {
            count = SearchText.FormatSelection(selected, selected <= MaxSizedSelection ? GetCachedSelectionSize() : null);
        }
        else
        {
            count = SearchText.FormatObjectCount(_baseTotal);
        }

        SetText(_countLabel, count);
        SetText(_stateLabel, SearchText.FormatStatus(_status));
    }

    private static void SetText(ToolStripItem item, string text)
    {
        if (!string.Equals(item.Text, text, StringComparison.Ordinal))
        {
            item.Text = text;
        }
    }

    private long? GetCachedSelectionSize()
    {
        long total = 0;
        foreach (int index in _list.SelectedIndices)
        {
            if (!TryGetItem(index, out var item))
            {
                return null;
            }

            total += item.Size ?? 0;
        }

        return total;
    }

    // Izabrane stavke koje su već stigle (za prevlačenje i meni, koji ne smeju da čekaju).
    private List<FileSearchItem> GetCachedSelection(out bool isComplete)
    {
        var items = new List<FileSearchItem>();
        isComplete = true;
        foreach (int index in _list.SelectedIndices)
        {
            if (TryGetItem(index, out var item))
            {
                items.Add(item);
            }
            else
            {
                isComplete = false;
            }

            if (items.Count >= MaxActionItems)
            {
                break;
            }
        }

        return items;
    }

    // Sve izabrane stavke; one koje lista još nije dobila (npr. posle Ctrl+A) traže se u većim delovima.
    private async Task<IReadOnlyList<FileSearchItem>?> GetSelectionAsync()
    {
        var count = _list.SelectedIndices.Count;
        if (count == 0 || _query is not { } query)
        {
            return [];
        }

        if (count > MaxActionItems)
        {
            UserMessages.ShowWarning(this, string.Format(CultureInfo.CurrentCulture, TooManyFormat, MaxActionItems));
            return null;
        }

        var indices = new int[count];
        _list.SelectedIndices.CopyTo(indices, 0);
        var items = new FileSearchItem?[count];
        var missing = false;
        for (var i = 0; i < count; i++)
        {
            if (TryGetItem(indices[i], out var item))
            {
                items[i] = item;
            }
            else
            {
                // Nedostaju samo osnovni rezultati (sadržaj otvorenih foldera je uvek tu); traže se po svom mestu.
                indices[i] = _rows.Resolve(indices[i]).BaseIndex;
                missing = true;
            }
        }

        if (missing)
        {
            var generation = _generation;
            var fetched = new Dictionary<int, FileSearchItem>();
            for (var i = 0; i < count; i++)
            {
                if (items[i] is not null)
                {
                    continue;
                }

                if (!fetched.TryGetValue(indices[i], out var item))
                {
                    FileSearchPage page;
                    try
                    {
                        page = await _provider.SearchAsync(query, indices[i], BulkPageSize, _queryStop.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        return null;
                    }
                    catch (FileSearchUnavailableException)
                    {
                        return null;
                    }

                    if (generation != _generation)
                    {
                        return null;
                    }

                    for (var j = 0; j < page.Items.Count; j++)
                    {
                        fetched[page.Offset + j] = page.Items[j];
                    }

                    fetched.TryGetValue(indices[i], out item);
                }

                items[i] = item;
            }
        }

        return [.. items.OfType<FileSearchItem>()];
    }

    private async void PlaySelection()
    {
        if (await GetSelectionAsync() is { Count: > 0 } items && GetPlayablePaths(items) is { Count: > 0 } paths)
        {
            _actions.Play(this, paths);
        }
    }

    private async void AddSelection()
    {
        if (await GetSelectionAsync() is { Count: > 0 } items && GetPlayablePaths(items) is { Count: > 0 } paths)
        {
            _actions.AddToPlaylist(this, paths);
        }
    }

    private async void EnqueueSelection()
    {
        if (await GetSelectionAsync() is { Count: > 0 } items && GetPlayablePaths(items) is { Count: > 0 } paths)
        {
            _actions.Enqueue(this, paths);
        }
    }

    // Otvaranje mnogo fajlova odjednom bi pokrenulo mnogo programa; preko granice se otvara samo fajl pod kursorom.
    private void OpenSelection()
    {
        var items = GetCachedSelection(out _);
        if (items.Count > MaxOpenItems && _list.FocusedItem?.Tag is FileSearchItem focused)
        {
            items = [focused];
        }

        foreach (var item in items.Take(MaxOpenItems))
        {
            ShellActions.Open(this, item.FullPath);
        }
    }

    private void OpenSelectedPath()
    {
        var target = _list.FocusedItem?.Tag as FileSearchItem ?? GetCachedSelection(out _).FirstOrDefault();
        if (target is not null)
        {
            ShellActions.OpenPath(this, target.FullPath);
        }
    }

    private void CopySelectedPaths() =>
        ShellActions.CopyPaths([.. GetCachedSelection(out _).Select(item => item.FullPath)]);

    private void CopySelectedFiles() =>
        ShellActions.CopyFiles([.. GetCachedSelection(out _).Select(item => item.FullPath)]);

    private void DragSelection()
    {
        var paths = GetCachedSelection(out _).Select(item => item.FullPath).ToArray();
        if (paths.Length > 0)
        {
            _list.DoDragDrop(new DataObject(DataFormats.FileDrop, paths), DragDropEffects.Copy | DragDropEffects.Link);
        }
    }

    // Stavke za pesme važe kad je bar jedna izabrana stavka pesma ili folder (ili kad nisu sve stigle).
    private bool PrepareContextMenu()
    {
        if (_list.SelectedIndices.Count == 0)
        {
            return false;
        }

        var items = GetCachedSelection(out var isComplete);
        var hasPlayable = !isComplete || items.Any(IsPlayable);
        _playItem.Enabled = hasPlayable;
        _addItem.Enabled = hasPlayable;
        _enqueueItem.Enabled = hasPlayable;
        return true;
    }
}
