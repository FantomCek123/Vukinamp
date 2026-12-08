using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using VukinamP.Core.Media;
using VukinamP.Core.Importing;
using VukinamP.Core.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Session;
using VukinamP.Sources.FileSearch;
using VukinamP.Sources.Metadata;
using VukinamP.UI.Diagnostics;
using VukinamP.UI.Errors;
using VukinamP.UI.MainWindow;
using VukinamP.UI.PlaylistWindow;
using VukinamP.Playback.Sleep;
using VukinamP.UI.Preferences;
using VukinamP.UI.Saving;
using VukinamP.UI.SearchWindow;
using VukinamP.UI.Settings;
using VukinamP.UI.Shell;
using VukinamP.UI.Shortcuts;
using VukinamP.UI.Skins;
using VukinamP.UI.SleepTimer;
using VukinamP.UI.Taskbar;
using VukinamP.UI.TransitionWindow;
using VukinamP.UI.Tray;
using VukinamP.UI.VideoWindow;
using VukinamP.UI.Visualization;
using VukinamP.UI.WinampVisualization;
using VukinamP.UI.Windows;
using VukinamP.WinampVis;

namespace VukinamP.UI;

/// <summary>
/// Glavni prozor u klasičnom Winamp rasporedu (<see cref="MainWindowLayout"/>), bez sistemskog okvira, nacrtan kroz
/// skin (<see cref="ISkin"/>). Razgovara samo sa <see cref="IPlayer"/>-om i čita njegov snimak.
/// </summary>
/// <remarks>
/// <para>
/// Prikaz se osvežava tajmerom (~30 Hz) i na promenu stanja plejera, ali se ponovo crta samo kad se stanje prikaza
/// (<see cref="MainWindowState"/>) promeni, pa plejer koji stoji ne troši procesor na crtanje.
/// </para>
/// <para>
/// Miš: dugmad reaguju kad se pusti taster iznad njih (kao u Winampu); glasnoća i balans se menjaju dok se vuku;
/// traka pozicije premotava tek kad se taster pusti, a dok se vuče, LCD i natpis pokazuju cilj. Klik na vreme
/// prebacuje proteklo i preostalo vreme. Pozadina i naslovna traka pomeraju prozor; desni klik otvara meni. Prevučeni
/// fajlovi se puštaju odmah. Prozor plejliste se lepi za glavni (snap), a zalepljen se kreće sa njim i ostaje zalepljen
/// i posle Ctrl+D. Tastatura: <see cref="ShortcutCatalog"/>.
/// </para>
/// <para>
/// Windows: ikona u tray-u dok program radi (levi klik vraća prozor, desni otvara meni), minimizovanje i zatvaranje
/// mogu da skriju prozor u tray (podešavanja), "uvek na vrhu", dugmad Prev, Play/Pause i Next u pregledu na traci
/// zadataka, a naslov prozora i opis ikone u tray-u su trenutna pesma. Program se zatvara stavkom "Exit", sleep
/// timer-om ili gašenjem Windowsa.
/// </para>
/// </remarks>
internal sealed class MainForm : Form
{
    private const string ProductTitle = "VukinamP";
    private const string WindowTitleSeparator = " - ";
    private const string MenuKeySeparator = "\t";
    private const string BalanceCenterText = "Balance: center";

    // Osvežavanje oko 30 puta u sekundi, kao snimak plejera; treptanje vremena u pauzi; trajanje obaveštenja u natpisu.
    private const int RefreshIntervalMilliseconds = 33;
    private const int BlinkIntervalMilliseconds = 500;
    private static readonly TimeSpan NoticeDuration = TimeSpan.FromSeconds(2.5);

    // Uvećanje: ceo broj piksela ekrana po pikselu skina, po 96 DPI.
    private const int DpiPerZoomStep = 96;
    private const float NormalSizeTitleScale = 1.4f;
    private const int DoubleSizeFactor = 2;

    private const float VolumeStep = 0.05f;
    private const int Percent = 100;

    // Windows poruke, odgovori na WM_NCHITTEST i stilovi prozora.
    private const int WmNcHitTest = 0x0084;
    private const int WmContextMenu = 0x007B;
    private const int WmCommand = 0x0111;
    private const int HtClient = 1;
    private const int HtCaption = 2;
    private const int WsMinimizeBox = 0x00020000;
    private const int WsSysMenu = 0x00080000;
    private const int LowWordMask = 0xFFFF;

    // Windows minimizovan prozor drži na (−32000, −32000); taj položaj se ne pamti.
    private const int MinimizedCoordinate = -32000;
    private const int HighWordShift = 16;

    private static readonly CompositeFormat DurationTitleFormat = CompositeFormat.Parse("{0} ({1})");
    private static readonly CompositeFormat VolumeFormat = CompositeFormat.Parse("Volume: {0}%");
    private static readonly CompositeFormat BalanceLeftFormat = CompositeFormat.Parse("Balance: {0}% left");
    private static readonly CompositeFormat BalanceRightFormat = CompositeFormat.Parse("Balance: {0}% right");
    private static readonly CompositeFormat SeekFormat = CompositeFormat.Parse("Seek to: {0} / {1} ({2}%)");
    private const string WinampNotFoundText = "Visualization: Winamp is not installed (its plug-ins are used)";
    private const string NoWinampPluginsText = "Visualization: no Winamp visualization plug-ins found";
    private const string VisHostFailedText = "Visualization: the plug-in host could not be started";
    private const string PlayText = "Play";
    private const string PauseText = "Pause";
    private const string SleepTimerEndedText = "Sleep timer ended";
    private const string UndoneText = "Undo: last playlist change undone";
    private const string NothingToUndoText = "Nothing to undo";
    private const string SaveLogText = "Save log…";
    private const string OpenLogFolderText = "Open log folder";
    private const string SignInRequiredText =
        "YouTube is asking to confirm that you are not a bot, so YouTube tracks cannot be played right now. "
        + "This usually passes on its own: wait a while (or change the network), then try again.";

    private readonly IPlayer _player;
    private readonly IMediaDownloadStatus _downloadStatus;
    private readonly ISettings _settings;
    private readonly ISkin _skin;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _doubleSizeItem;
    private readonly ToolStripMenuItem _playlistItem;
    private readonly ToolStripMenuItem _queueItem;
    private readonly ToolStripMenuItem _visualizationMenu;
    private readonly WinampVisController _winampVis;
    private ToolStripMenuItem? _visualizationWindowItem;
    private ToolStripMenuItem? _visualizationPluginMenu;
    private ToolStripMenuItem? _visualizationConfigureItem;
    private bool _restartWinampVis;
    private readonly VisualizationView _visualization;
    private readonly ToolStripMenuItem _alwaysOnTopItem;
    private readonly ToolStripMenuItem _muteItem;
    private readonly ToolStripMenuItem _undoItem;
    private readonly ContextMenuStrip _trayMenu;
    private readonly ToolStripMenuItem _trayPlayPauseItem;
    private readonly ToolStripMenuItem _trayMuteItem;
    private readonly TrayIcon _trayIcon;
    private readonly Icon _icon;
    private readonly Font _boldMenuFont;
    private readonly SleepTimerMenu _sleepTimerMenu;
    private readonly SleepTimerMenu _traySleepTimerMenu;
    private TaskbarThumbButtons? _taskbarButtons;
    private bool _isExitRequested;
    private readonly TrackAdder _adder;
    private readonly PlaylistForm _playlistForm;
    private readonly PreferencesForm _preferencesForm;
    private readonly TransitionForm _transitionForm;
    private readonly SearchForm _searchForm;
    private readonly VideoForm? _videoForm;
    private readonly VideoPresenter? _video;
    private readonly PlayingFileSaver _saver;
    private readonly ToolStripMenuItem _videoItem;
    private readonly HoverToolTip _toolTip;
    private readonly Bitmap _measureBitmap = new(1, 1);
    private readonly Graphics _measureGraphics;
    private readonly int _baseZoom;

    private int _zoom;
    private bool _isDoubleSize = true;
    private bool _isActive = true;
    private MainWindowState? _drawn;
    private LcdTimeMode _timeMode = LcdTimeMode.Elapsed;
    private Rectangle _lastBounds;

    // Raspored prozora za sesiju; čita ga nit periodičnog čuvanja, pa se samo zamenjuje.
    private volatile WindowLayout _windowLayout;
    private bool _isLayoutTracked;
    private bool _isClosing;

    // Dugme pritisnuto mišem i da li je miš još iznad njega.
    private MainWindowPart _pressed;
    private bool _isPressedOver;

    // Slajder ili traka pozicije koja se vuče, i položaj klizača.
    private MainWindowPart _dragging;
    private double _dragFraction;

    // Pokretni natpis: tekst, kad je prikazan i njegova širina; kratko obaveštenje (npr. dodato u queue).
    private string _title = string.Empty;
    private TimeSpan _titleShownAt;
    private float _titleWidth;
    private string? _notice;

    // Natpis dok traje posao čiji se kraj ne zna unapred (čitanje YouTube linka); stoji dok se ne skloni.
    private string? _busyNotice;
    private TimeSpan _noticeUntil;

    /// <param name="importer">Pronalazi pesme u dodatim i prevučenim fajlovima i folderima.</param>
    /// <param name="windows">Zapamćen raspored prozora (npr. otvoren prozor plejliste).</param>
    /// <param name="downloadStatus">Stanje skidanja YouTube pesama (natpis dok se pesma skida, oznake u plejlisti).</param>
    /// <param name="prefetcher">Skida YouTube pesmu stavljenu na vrh queue-a unapred, dok nešto drugo svira.</param>
    /// <param name="search">Pretraga fajlova za prozor "Search" (Everything ili sopstveni indeks).</param>
    /// <param name="logActions">"Save log…" i "Open log folder" (meni i Preferences); bez njih stavki nema.</param>
    /// <param name="video">Slika iz video fajlova (prozor "Video"); bez nje prozora i stavke nema.</param>
    /// <param name="visualizationDirectory">Folder za podešavanja Winamp vizualizacionih dodataka.</param>
    /// <param name="visualizationLogger">Dnevnik Winamp vizualizacija.</param>
    /// <param name="savableFiles">Fajl koji Ctrl+S kopira (lokalni ili iz YouTube keša); bez njega samo lokalni fajlovi.</param>
    /// <param name="saveLogger">Dnevnik čuvanja fajla (Ctrl+S).</param>
    public MainForm(
        IPlayer player,
        ISettings settings,
        ISkin skin,
        ITrackImporter importer,
        TrackMetadataLoader metadata,
        WindowLayout windows,
        IMediaDownloadStatus downloadStatus,
        IMediaPrefetcher prefetcher,
        IFileSearchProvider search,
        LogActions? logActions = null,
        VideoServices? video = null,
        string? visualizationDirectory = null,
        Microsoft.Extensions.Logging.ILogger<WinampVisController>? visualizationLogger = null,
        SavableFileLocator? savableFiles = null,
        Microsoft.Extensions.Logging.ILogger<PlayingFileSaver>? saveLogger = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(importer);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(downloadStatus);
        ArgumentNullException.ThrowIfNull(prefetcher);
        ArgumentNullException.ThrowIfNull(search);

        _downloadStatus = downloadStatus;

        _windowLayout = windows;

        _player = player;
        _settings = settings;
        _skin = skin;
        _visualization = new VisualizationView(
            player,
            settings,
            MainWindowLayout.Visualization.Width,
            MainWindowLayout.Visualization.Height);
        _measureGraphics = Graphics.FromImage(_measureBitmap);
        _measureGraphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        Text = ProductTitle;
        _icon = AppIcon.Load();
        Icon = _icon;
        TopMost = settings.GetValue(AlwaysOnTopSetting.Instance);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        _toolTip = new HoverToolTip(this);
        _baseZoom = Math.Max(1, DeviceDpi / DpiPerZoomStep);
        _isDoubleSize = windows.DoubleSize;
        _zoom = _baseZoom * (_isDoubleSize ? DoubleSizeFactor : 1);

        _adder = new TrackAdder(player, importer, metadata, () => _playlistForm?.TargetPlaylistId, SetBusyNotice, ShowNotice, prefetcher);
        _playlistForm = new PlaylistForm(player, settings, skin, _adder, _zoom, TextZoom, ShowNotice, action => ExecuteShortcut(action), downloadStatus);
        _playlistForm.VisibleChanged += (_, _) => OnPlaylistVisibleChanged();
        _preferencesForm = new PreferencesForm(settings, logActions is null ? null : owner => logActions.SaveLog(owner, ShowNotice));
        _transitionForm = new TransitionForm(player, settings);

        // Pronađeni fajlovi idu istim putem kao prevučeni: u izabranu plejlistu (i odmah svira), ili u queue.
        _searchForm = new SearchForm(search, settings, new SearchActions(
            _adder.PlayPaths,
            (owner, paths) => _adder.AddPaths(owner, paths, playlistId: null, insertIndex: null),
            _adder.EnqueuePaths,
            LoadSubtitlesFromSearch,
            () => PlayerShortcuts.TogglePause(player)));

        // Winamp vizualizacije (Ctrl+Shift+K): dodatak iz instaliranog Winampa u pomoćnom programu; njegove komande
        // plejera (npr. MilkDrop tasteri) izvršava plejer.
        _winampVis = new WinampVisController(
            player,
            settings,
            visualizationDirectory ?? Path.Combine(Path.GetTempPath(), "VukinamP", "Visualization"),
            ExecuteWinampCommand,
            visualizationLogger);
        _winampVis.RunningChanged += (_, _) => OnWinampVisRunningChanged();
        ApplyAlwaysOnTop();

        // Ctrl+S: kopija fajla koji svira (pita gde, ili u zadate foldere); ishod se javlja i na slici prozora "Video".
        _saver = new PlayingFileSaver(player, settings, savableFiles ?? new SavableFileLocator(youTubeAudioPath: null), ShowSaveNotice, logger: saveLogger);

        // Prozor "Video": otvara se sam kad krene pesma sa slikom; slika prati poziciju zvuka.
        if (video is not null)
        {
            _videoForm = new VideoForm(skin, ExecuteShortcut, _zoom) { SnapTargets = GetVideoSnapTargets };
            _videoForm.VisibleChanged += (_, _) =>
            {
                _videoItem!.Checked = _videoForm.Visible;
                UpdateWindowLayout();
            };
            _videoForm.LocationChanged += (_, _) => UpdateWindowLayout();
            _videoForm.SizeChanged += (_, _) => UpdateWindowLayout();
            _video = new VideoPresenter(
                player,
                settings,
                _videoForm,
                this,
                video,
                () => _preferencesForm.Open(this, SettingGroups.Video.Id),
                SaveFile)
            {
                // Isključen prozor ostaje isključen i posle ponovnog pokretanja.
                IsClosedByUser = windows.VideoClosed,
            };

            // Zatvaranje krstićem isključuje prozor (presenter to upiše pre ovoga), pa raspored za sesiju mora da se osveži.
            _videoForm.Dismissed += (_, _) => UpdateWindowLayout();
        }

        ApplyZoom();
        RestoreWindows(windows);

        // Raspored za sesiju prati svako pomeranje i promenu veličine (čuva se periodično, samo kad se promeni).
        _playlistForm.LocationChanged += (_, _) => UpdateWindowLayout();
        _playlistForm.SizeChanged += (_, _) => UpdateWindowLayout();
        _preferencesForm.LocationChanged += (_, _) => UpdateWindowLayout();
        _transitionForm.LocationChanged += (_, _) => UpdateWindowLayout();
        _searchForm.LocationChanged += (_, _) => UpdateWindowLayout();
        _searchForm.SizeChanged += (_, _) => UpdateWindowLayout();

        var add = new ToolStripMenuItem(WithKey("Add files or folder…", ShortcutAction.ShowSearch));
        add.Click += (_, _) => ShowSearch();
        var addUrl = new ToolStripMenuItem(WithKey("Add URL…", ShortcutAction.AddUrl));
        addUrl.Click += (_, _) => _adder.AddUrl(this);
        var searchFiles = new ToolStripMenuItem(WithKey("Search files…", ShortcutAction.ShowSearch));
        searchFiles.Click += (_, _) => ShowSearch();
        var saveFile = new ToolStripMenuItem(WithKey("Save file…", ShortcutAction.SaveFile));
        saveFile.Click += (_, _) => SaveFile();
        var clear = new ToolStripMenuItem("Clear all");
        clear.Click += (_, _) => _player.ClearAll();
        _undoItem = new ToolStripMenuItem(WithKey("Undo", ShortcutAction.Undo));
        _undoItem.Click += (_, _) => Undo();
        _playlistItem = new ToolStripMenuItem(WithKey("Playlist editor", ShortcutAction.TogglePlaylistEditor));
        _playlistItem.Click += (_, _) => TogglePlaylistWindow();
        _queueItem = new ToolStripMenuItem("Show queue");
        _queueItem.Click += (_, _) => ToggleQueue();
        _visualizationMenu = CreateVisualizationMenu();
        _doubleSizeItem = new ToolStripMenuItem(WithKey("Double size", ShortcutAction.ToggleDoubleSize));
        _doubleSizeItem.Click += (_, _) => ToggleDoubleSize();
        _videoItem = new ToolStripMenuItem(WithKey("Video window", ShortcutAction.ToggleVideoWindow)) { Visible = _video is not null };
        _videoItem.Click += (_, _) => _video?.ToggleWindow();
        var transition = new ToolStripMenuItem(WithKey("Transition properties…", ShortcutAction.ShowTransition));
        transition.Click += (_, _) => ShowTransition();
        var preferences = new ToolStripMenuItem(WithKey("Preferences…", ShortcutAction.ShowPreferences));
        preferences.Click += (_, _) => ShowPreferences();
        var shortcuts = new ToolStripMenuItem(WithKey("Keyboard shortcuts…", ShortcutAction.ShowShortcuts));
        shortcuts.Click += (_, _) => ShortcutsDialog.Show(this);
        _alwaysOnTopItem = new ToolStripMenuItem(WithKey("Always on top", ShortcutAction.ToggleAlwaysOnTop));
        _alwaysOnTopItem.Click += (_, _) => ToggleAlwaysOnTop();
        _muteItem = new ToolStripMenuItem(WithKey("Mute", ShortcutAction.ToggleMute));
        _muteItem.Click += (_, _) => ToggleMute();
        _sleepTimerMenu = new SleepTimerMenu(player, settings, () => Visible ? this : null, ShowNotice);
        var exit = new ToolStripMenuItem("Exit");
        exit.Click += (_, _) => ExitApplication();

        _menu = new ContextMenuStrip();
        _menu.Items.AddRange(
        [
            add, addUrl, searchFiles, saveFile, clear, _undoItem, new ToolStripSeparator(), _playlistItem, _queueItem, _videoItem, _visualizationMenu, transition, _doubleSizeItem, _alwaysOnTopItem,
            new ToolStripSeparator(), _muteItem, _sleepTimerMenu.Root, new ToolStripSeparator(), preferences, shortcuts,
        ]);

        // Dijagnostika za prijavu problema: ZIP sa logom i podešavanjima, i folder logova u Exploreru.
        if (logActions is not null)
        {
            var saveLog = new ToolStripMenuItem(SaveLogText);
            saveLog.Click += (_, _) => logActions.SaveLog(this, ShowNotice);
            var openLogFolder = new ToolStripMenuItem(OpenLogFolderText);
            openLogFolder.Click += (_, _) => logActions.OpenLogFolder(this);
            _menu.Items.AddRange([saveLog, openLogFolder]);
        }

        _menu.Items.AddRange([new ToolStripSeparator(), exit]);
        MenuShortcutText.Apply(_menu.Items);

        // Meni ikone u tray-u: osnovne komande plejera i izlaz, i kad je prozor skriven.
        _boldMenuFont = new Font(_menu.Font, FontStyle.Bold);
        var show = new ToolStripMenuItem("Show VukinamP") { Font = _boldMenuFont };
        show.Click += (_, _) => BringToForeground();
        _trayPlayPauseItem = new ToolStripMenuItem(PlayText);
        _trayPlayPauseItem.Click += (_, _) => _player.PlayPause();
        var trayPrevious = new ToolStripMenuItem("Previous");
        trayPrevious.Click += (_, _) => _player.Previous();
        var trayNext = new ToolStripMenuItem("Next");
        trayNext.Click += (_, _) => _player.Next();
        var trayStop = new ToolStripMenuItem("Stop");
        trayStop.Click += (_, _) => _player.Stop();
        _trayMuteItem = new ToolStripMenuItem("Mute");
        _trayMuteItem.Click += (_, _) => ToggleMute();
        _traySleepTimerMenu = new SleepTimerMenu(player, settings, () => Visible ? this : null, ShowNotice);
        var trayExit = new ToolStripMenuItem("Exit");
        trayExit.Click += (_, _) => ExitApplication();

        _trayMenu = new ContextMenuStrip();
        _trayMenu.Items.AddRange(
        [
            show, new ToolStripSeparator(), _trayPlayPauseItem, trayPrevious, trayNext, trayStop, new ToolStripSeparator(),
            _trayMuteItem, _traySleepTimerMenu.Root, new ToolStripSeparator(), trayExit,
        ]);
        _trayMenu.Opening += (_, _) => UpdateTrayMenu();
        _trayIcon = new TrayIcon(_trayMenu, ProductTitle);
        _trayIcon.RestoreRequested += (_, _) => BringToForeground();

        _refreshTimer = new System.Windows.Forms.Timer { Interval = RefreshIntervalMilliseconds };
        _refreshTimer.Tick += (_, _) => RefreshView();
        _refreshTimer.Start();

        _player.StateChanged += OnPlayerStateChanged;
        _player.PausedAfterFailures += OnPausedAfterFailures;
        _player.SleepTimerElapsed += OnSleepTimerElapsed;
        _settings.Changed += OnSettingsChanged;
        _skin.FontChanged += OnSkinFontChanged;
    }

    // Prozor bez okvira i dalje ima sistemski meni i minimizovanje (klik na traku zadataka, Alt+Space).
    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.Style |= WsMinimizeBox | WsSysMenu;
            return parameters;
        }
    }

    /// <summary>Kratko obaveštenje u natpisu (npr. pesma dodata u queue koji se ne vidi).</summary>
    public void ShowNotice(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        _notice = text;
        _noticeUntil = _clock.Elapsed + NoticeDuration;
        RefreshView();
    }

    /// <summary>
    /// Obaveštenje sa bilo koje niti (npr. preuzimanje FFmpeg-a u pozadini): ide u natpis glavnog prozora i na sliku u
    /// prozoru "Video".
    /// </summary>
    public void ShowNoticeFromAnyThread(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        BeginInvoke(() =>
        {
            if (!IsDisposed)
            {
                ShowSaveNotice(text);
            }
        });
    }

    /// <summary>
    /// Izvori sa komandne linije ("Open with", dvoklik na fajl, druga instanca): prozor se izdiže, a pesme se dodaju u
    /// izabranu plejlistu i prva odmah svira (kao prevučene u glavni prozor). Bez izvora se samo izdiže prozor.
    /// </summary>
    public void OpenSources(IReadOnlyList<string> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        if (IsDisposed || _isClosing)
        {
            return;
        }

        BringToForeground();
        if (sources.Count > 0)
        {
            _adder.PlayPaths(this, sources);
        }
    }

    /// <summary>Natpis dok traje posao (npr. "Loading from YouTube…"); null ga sklanja.</summary>
    public void SetBusyNotice(string? text)
    {
        _busyNotice = text;
        RefreshView();
    }

    /// <summary>Izvršava prečicu; prozor plejliste ovde šalje one koje ne obrađuje sam. Vraća da li je izvršena.</summary>
    public bool ExecuteShortcut(ShortcutAction action)
    {
        if (PlayerShortcuts.TryExecute(_player, _settings, action))
        {
            return true;
        }

        switch (action)
        {
            case ShortcutAction.VolumeUp:
                ShowVolumeOnVideo(ChangeVolume(VolumeStep));
                return true;
            case ShortcutAction.VolumeDown:
                ShowVolumeOnVideo(ChangeVolume(-VolumeStep));
                return true;
            case ShortcutAction.AddUrl:
                _adder.AddUrl(this);
                return true;
            case ShortcutAction.ToggleVisualizationWindow:
                ToggleVisualizationWindow();
                return true;
            case ShortcutAction.TogglePlaylistEditor:
                TogglePlaylistWindow();
                return true;
            case ShortcutAction.ToggleDoubleSize:
                ToggleDoubleSize();
                return true;
            case ShortcutAction.ShowShortcuts:
                ShortcutsDialog.Show(this);
                return true;
            case ShortcutAction.ShowPreferences:
                ShowPreferences();
                return true;
            case ShortcutAction.ShowTransition:
                ShowTransition();
                return true;
            case ShortcutAction.ToggleAlwaysOnTop:
                ToggleAlwaysOnTop();
                return true;
            case ShortcutAction.ShowSearch:
                ShowSearch();
                return true;
            case ShortcutAction.Undo:
                Undo();
                return true;
            case ShortcutAction.ToggleVideoWindow when _video is not null:
                _video.ToggleWindow();
                return true;
            case ShortcutAction.AudioDelayIncrease when _video is not null:
                ShowNotice(_video.StepAudioDelay(1));
                return true;
            case ShortcutAction.AudioDelayDecrease when _video is not null:
                ShowNotice(_video.StepAudioDelay(-1));
                return true;
            case ShortcutAction.AudioDelayReset when _video is not null:
                ShowNotice(_video.StepAudioDelay(0));
                return true;
            case ShortcutAction.SubtitleDelayIncrease when _video is not null:
                ShowNotice(_video.StepSubtitleDelay(1));
                return true;
            case ShortcutAction.SubtitleDelayDecrease when _video is not null:
                ShowNotice(_video.StepSubtitleDelay(-1));
                return true;
            case ShortcutAction.ToggleFullscreen when _video is not null:
                _video.ToggleFullscreen();
                return true;
            case ShortcutAction.ExitFullscreen when _video is not null:
                _video.ExitFullscreen();
                return true;
            case ShortcutAction.CycleAspectRatio when _video is not null:
                _video.CycleAspectRatio();
                return true;
            case ShortcutAction.TakeSnapshot when _video is not null:
                _ = _video.TakeSnapshotAsync();
                return true;
            case ShortcutAction.SaveFile:
                SaveFile();
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Dugmad u pregledu prozora na traci zadataka (composition root ih pravi kad prozor dobije ručku); prozor im
    /// prosleđuje poruke Windowsa i stanje plejera.
    /// </summary>
    public void AttachTaskbarButtons(TaskbarThumbButtons buttons)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        _taskbarButtons = buttons;
    }

    /// <summary>Zatvara program (Exit u menijima, sleep timer); zatvaranje u tray ovde ne važi.</summary>
    public void ExitApplication()
    {
        if (IsDisposed)
        {
            return;
        }

        _isExitRequested = true;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _player.StateChanged -= OnPlayerStateChanged;
            _player.PausedAfterFailures -= OnPausedAfterFailures;
            _player.SleepTimerElapsed -= OnSleepTimerElapsed;
            _settings.Changed -= OnSettingsChanged;
            _skin.FontChanged -= OnSkinFontChanged;
            _refreshTimer.Dispose();
            _trayIcon.Dispose();
            _trayMenu.Dispose();
            _menu.Dispose();
            _boldMenuFont.Dispose();
            _sleepTimerMenu.Dispose();
            _traySleepTimerMenu.Dispose();
            _icon.Dispose();
            _toolTip.Dispose();
            _playlistForm.Dispose();
            _preferencesForm.Dispose();
            _transitionForm.Dispose();
            _searchForm.Dispose();
            _video?.Dispose();
            _videoForm?.Dispose();
            _winampVis.Dispose();
            _measureGraphics.Dispose();
            _measureBitmap.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void WndProc(ref Message m)
    {
        // Windows je napravio dugme prozora na traci zadataka (i posle povratka iz tray-a): dodaju se Prev, Play, Next.
        if (m.Msg == TaskbarThumbButtons.ButtonCreatedMessage)
        {
            _taskbarButtons?.OnButtonCreated(TaskbarButtons.ShowsPause(_player.Snapshot.Status));
        }

        switch (m.Msg)
        {
            case WmCommand when TaskbarButtons.TryGetClicked(m.WParam, out var button):
                TaskbarButtons.Execute(_player, button);
                return;

            case WmNcHitTest:
                base.WndProc(ref m);

                // Pozadina i naslovna traka se ponašaju kao naslov prozora: vučenjem se pomera prozor.
                if (m.Result == HtClient && _dragging == MainWindowPart.None && IsMoveArea(PointToClient(ToScreenPoint(m.LParam))))
                {
                    m.Result = HtCaption;
                }

                return;

            case WmContextMenu:
                // Svoj meni i na naslovnoj traci; sa tastature (Shift+F10) stiže −1, pa meni ide u ugao prozora.
                ShowMenu(m.LParam == new IntPtr(-1) ? PointToScreen(Point.Empty) : ToScreenPoint(m.LParam));
                return;

            case MovingRect.WmMoving:
                // Lepljenje za ivice ekrana, i za prozor plejliste kad nije već zalepljen (tada se kreće zajedno).
                // Isto i za prozor "Video".
                var moving = MovingRect.Read(m.LParam);
                var targets = new List<Rectangle>();
                if (_playlistForm.Visible && WindowSnap.GetDockSide(Bounds, _playlistForm.Bounds) == DockSide.None)
                {
                    targets.Add(_playlistForm.Bounds);
                }

                if (_videoForm is { Visible: true, IsFullscreen: false } videoForm && WindowSnap.GetDockSide(Bounds, videoForm.Bounds) == DockSide.None)
                {
                    targets.Add(videoForm.Bounds);
                }

                MovingRect.Write(m.LParam, WindowSnap.Snap(moving, targets, Screen.FromRectangle(moving).WorkingArea));
                break;
        }

        base.WndProc(ref m);
    }

    /// <summary>Trenutni raspored prozora za čuvanje sesije; bezbedno sa bilo koje niti, i posle zatvaranja.</summary>
    public WindowLayout WindowLayout => _windowLayout;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        if (_windowLayout.PlaylistVisible)
        {
            _playlistForm.ShowBelow(this);
        }

        if (_windowLayout.VideoVisible)
        {
            _video?.ShowAtStartup();
        }

        if (_windowLayout.VisualizationVisible)
        {
            _winampVis.Start();
        }

        _isLayoutTracked = true;
        UpdateWindowLayout();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        // X i Alt+F4 uz "Close to tray" samo skrivaju prozor; Exit, sleep timer i gašenje Windowsa zatvaraju program.
        if (e.CloseReason == CloseReason.UserClosing && !_isExitRequested && _settings.GetValue(CloseToTraySetting.Instance))
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        // Prozor plejliste se zatvara zajedno sa glavnim; to nije korisnikov izbor i ne sme da uđe u sesiju.
        _isClosing = true;
        base.OnFormClosing(e);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);

        // Minimizovan prozor uz "Minimize to tray" nestaje sa trake zadataka (ostaje ikona u tray-u).
        if (WindowState == FormWindowState.Minimized && Visible && _settings.GetValue(MinimizeToTraySetting.Instance))
        {
            BeginInvoke(HideMinimized);
        }
    }

    protected override void OnMove(EventArgs e)
    {
        base.OnMove(e);
        FollowWithPlaylist(_lastBounds, _playlistForm.Bounds);
        UpdateWindowLayout();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Ceo prozor crta OnPaint; brisanje pozadine bi samo treperilo.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var state = _drawn ??= BuildState(_player.Snapshot);
        var graphics = e.Graphics;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.ScaleTransform(_zoom, _zoom);
        MainWindowRenderer.Draw(graphics, _skin, state);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _isActive = true;
        RefreshView();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        _isActive = false;
        RefreshView();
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
            _adder.PlayPaths(this, paths);
        }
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

        var point = ToSkinPoint(e.Location);
        var part = MainWindowLayout.HitTest(point);
        switch (part)
        {
            case MainWindowPart.Volume:
            case MainWindowPart.Balance:
                StartDrag(part, point.X);
                break;
            case MainWindowPart.PositionBar:
                if (_player.Snapshot is { CanSeek: true, Duration: { } duration } && duration > TimeSpan.Zero)
                {
                    StartDrag(part, point.X);
                }

                break;
            case MainWindowPart.Time:
                _timeMode = _timeMode == LcdTimeMode.Elapsed ? LcdTimeMode.Remaining : LcdTimeMode.Elapsed;
                break;
            case MainWindowPart.Visualization:
                CycleVisualization();
                break;
            case MainWindowPart.None:
            case MainWindowPart.TitleBar:
                break;
            default:
                _pressed = part;
                _isPressedOver = true;
                Capture = true;
                break;
        }

        RefreshView();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);

        var point = ToSkinPoint(e.Location);
        var isIdle = _dragging == MainWindowPart.None && _pressed == MainWindowPart.None;
        _toolTip.Update(isIdle ? WindowToolTips.Get(MainWindowLayout.HitTest(point)) : null, e.Location);

        if (_dragging != MainWindowPart.None)
        {
            UpdateDrag(point.X);
            RefreshView();
        }
        else if (_pressed != MainWindowPart.None)
        {
            _isPressedOver = MainWindowLayout.HitTest(point) == _pressed;
            RefreshView();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseUp(e);

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        if (_dragging == MainWindowPart.PositionBar && _player.Snapshot.Duration is { } duration)
        {
            _player.Seek(duration * _dragFraction);
        }

        var released = _pressed;
        var isOver = released != MainWindowPart.None && MainWindowLayout.HitTest(ToSkinPoint(e.Location)) == released;
        _dragging = MainWindowPart.None;
        _pressed = MainWindowPart.None;
        Capture = false;

        if (isOver)
        {
            Activate(released);
        }

        RefreshView();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _toolTip.Hide();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);

        // Miš je otet (Alt+Tab, dijalog): vučenje se prekida bez premotavanja.
        if (!Capture && (_dragging != MainWindowPart.None || _pressed != MainWindowPart.None))
        {
            _dragging = MainWindowPart.None;
            _pressed = MainWindowPart.None;
            RefreshView();
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseWheel(e);
        ChangeVolume(Math.Sign(e.Delta) * VolumeStep);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        ExecuteShortcut(ShortcutCatalog.Find(keyData, ShortcutScope.MainWindow)) || base.ProcessCmdKey(ref msg, keyData);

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

    private string GetTrackTitle(PlayerSnapshot snapshot)
    {
        if (snapshot.Track is not { } track)
        {
            return ProductTitle;
        }

        var name = TrackRowText.GetName(track);

        // Dok se YouTube pesma skida, natpis kaže dokle je stiglo, da ne izgleda kao da plejer ne reaguje.
        if (snapshot.Status == PlayerStatus.Loading
            && TrackRowText.GetLoadingTitle(name, _downloadStatus.GetState(track.Location)) is { } loading)
        {
            return loading;
        }

        var duration = snapshot.Duration ?? track.Duration;
        return duration is { } known && known > TimeSpan.Zero
            ? string.Format(CultureInfo.CurrentCulture, DurationTitleFormat, name, LcdTime.FormatDuration(known))
            : name;
    }

    private static int ToPercent(double fraction) => (int)Math.Round(fraction * Percent);

    private static string GetBalanceText(float balance) => balance switch
    {
        0f => BalanceCenterText,
        < 0f => string.Format(CultureInfo.CurrentCulture, BalanceLeftFormat, ToPercent(-balance)),
        _ => string.Format(CultureInfo.CurrentCulture, BalanceRightFormat, ToPercent(balance)),
    };

    private Point ToSkinPoint(Point client) => new(client.X / _zoom, client.Y / _zoom);

    private bool IsMoveArea(Point client) =>
        MainWindowLayout.HitTest(ToSkinPoint(client)) is MainWindowPart.None or MainWindowPart.TitleBar;

    // Promena veličine (Ctrl+D) menja oba prozora; zalepljen prozor plejliste ostaje zalepljen na istoj strani.
    private void ApplyZoom()
    {
        var oldMain = Bounds;
        var oldPlaylist = _playlistForm.Bounds;

        _zoom = _baseZoom * (_isDoubleSize ? DoubleSizeFactor : 1);
        ClientSize = new Size(MainWindowLayout.Size.Width * _zoom, MainWindowLayout.Size.Height * _zoom);
        _playlistForm.SetZoom(_zoom, TextZoom);
        if (_videoForm is not null)
        {
            _videoForm.Zoom = _zoom;
        }

        FollowWithPlaylist(oldMain, oldPlaylist);
        Invalidate();
    }

    // Prozor plejliste (i prozor "Video") koji je bio zalepljen uz stari položaj glavnog prozora prati njegov novi
    // položaj i veličinu.
    private void FollowWithPlaylist(Rectangle oldMain, Rectangle oldPlaylist)
    {
        var side = oldMain.IsEmpty ? DockSide.None : WindowSnap.GetDockSide(oldMain, oldPlaylist);
        var oldVideo = _videoForm?.Bounds ?? Rectangle.Empty;
        var videoSide = oldMain.IsEmpty || _videoForm is not { Visible: true, IsFullscreen: false }
            ? DockSide.None
            : WindowSnap.GetDockSide(oldMain, oldVideo);
        _lastBounds = Bounds;
        if (side != DockSide.None)
        {
            _playlistForm.Location = WindowSnap.Reattach(side, oldMain, oldPlaylist, Bounds, _playlistForm.Size);
        }

        if (videoSide != DockSide.None && _videoForm is not null)
        {
            _videoForm.Location = WindowSnap.Reattach(videoSide, oldMain, oldVideo, Bounds, _videoForm.Size);
        }
    }

    // Prozor "Video" se lepi za glavni prozor i prozor plejliste (kad su vidljivi).
    private IEnumerable<Rectangle> GetVideoSnapTargets()
    {
        if (Visible && WindowState != FormWindowState.Minimized)
        {
            yield return Bounds;
        }

        if (_playlistForm.Visible)
        {
            yield return _playlistForm.Bounds;
        }
    }

    private void OnPlaylistVisibleChanged()
    {
        UpdateWindowLayout();
        RefreshView();
    }

    // Zapamćen raspored iz prošlog pokretanja. Prozor zapamćen na monitoru koji više nije priključen se premešta na
    // radnu površinu. Glavni prozor ide prvi, da njegovo pomeranje ne povuče prozor plejliste.
    private void RestoreWindows(WindowLayout windows)
    {
        if (windows.MainLocation is { } main)
        {
            StartPosition = FormStartPosition.Manual;
            Location = WindowRestore.Fit(ToPoint(main), Size);
        }

        if (windows.PlaylistSize is { } size)
        {
            _playlistForm.Restore(location: null, new Size(size.Width, size.Height));
        }

        if (windows.PlaylistLocation is { } playlist)
        {
            _playlistForm.Restore(WindowRestore.Fit(ToPoint(playlist), _playlistForm.Size), skinSize: null);
        }

        if (windows.PreferencesLocation is { } preferences)
        {
            _preferencesForm.RestoreLocation(WindowRestore.Fit(ToPoint(preferences), _preferencesForm.Size));
        }

        if (windows.TransitionLocation is { } transition)
        {
            _transitionForm.RestoreLocation(WindowRestore.Fit(ToPoint(transition), _transitionForm.Size));
        }

        if (windows.SearchSize is { } searchSize)
        {
            _searchForm.RestoreLayout(location: null, new Size(searchSize.Width, searchSize.Height));
        }

        if (windows.SearchLocation is { } search)
        {
            _searchForm.RestoreLayout(WindowRestore.Fit(ToPoint(search), _searchForm.Size), size: null);
        }

        // Veličina prozora "Video" je stalna; pamti se samo položaj.
        if (_videoForm is not null && windows.VideoLocation is { } video)
        {
            _videoForm.RestoreLocation(WindowRestore.Fit(ToPoint(video), _videoForm.Size));
        }
    }

    // Novi raspored za sesiju iz stanja prozora. Minimizovanje i zatvaranje glavnog prozora sakrivaju i ostale (i
    // pomeraju glavni van ekrana), ali raspored ostaje kakav je bio pre toga.
    private void UpdateWindowLayout()
    {
        // Pre prikaza (vraćanje rasporeda) prozori još nisu gde treba, a plejlista nije otvorena.
        if (!_isLayoutTracked || _isClosing || WindowState == FormWindowState.Minimized || Left <= MinimizedCoordinate)
        {
            return;
        }

        var layout = _windowLayout;
        var playlistLocation = _playlistForm.SavedLocation;
        var search = _searchForm.SavedBounds;
        var video = _videoForm?.SavedBounds;
        _windowLayout = layout with
        {
            VisualizationVisible = _winampVis.IsRunning,
            VideoVisible = _videoForm?.Visible ?? layout.VideoVisible,
            VideoClosed = _video?.IsClosedByUser ?? layout.VideoClosed,
            VideoLocation = video is { } videoBounds ? ToWindowPoint(videoBounds.Location) : layout.VideoLocation,
            VideoSize = video is { } videoArea && WindowSize.IsValid(videoArea.Width, videoArea.Height)
                ? new WindowSize(videoArea.Width, videoArea.Height)
                : layout.VideoSize,
            SearchLocation = search is { } searchBounds ? ToWindowPoint(searchBounds.Location) : layout.SearchLocation,
            SearchSize = search is { } searchArea && WindowSize.IsValid(searchArea.Width, searchArea.Height)
                ? new WindowSize(searchArea.Width, searchArea.Height)
                : layout.SearchSize,
            PlaylistVisible = _playlistForm.Visible,
            DoubleSize = _isDoubleSize,
            MainLocation = ToWindowPoint(Location),
            PlaylistLocation = playlistLocation is { } point ? ToWindowPoint(point) : layout.PlaylistLocation,
            PlaylistSize = playlistLocation is null ? layout.PlaylistSize : new WindowSize(_playlistForm.SkinSize.Width, _playlistForm.SkinSize.Height),
            PreferencesLocation = _preferencesForm.SavedLocation is { } preferences ? ToWindowPoint(preferences) : layout.PreferencesLocation,
            TransitionLocation = _transitionForm.SavedLocation is { } transition ? ToWindowPoint(transition) : layout.TransitionLocation,
        };
    }

    private static Point ToPoint(WindowPoint point) => new(point.X, point.Y);

    private static WindowPoint ToWindowPoint(Point point) => new(point.X, point.Y);

    private void ToggleDoubleSize()
    {
        _isDoubleSize = !_isDoubleSize;
        ApplyZoom();
        UpdateWindowLayout();
    }

    private void TogglePlaylistWindow()
    {
        if (_playlistForm.Visible)
        {
            _playlistForm.Hide();
        }
        else
        {
            _playlistForm.ShowBelow(this);
        }
    }

    // Podmeni kao Winamp "Visualization": režimi (trenutni je štikliran) i strana podešavanja.
    private ToolStripMenuItem CreateVisualizationMenu()
    {
        var menu = new ToolStripMenuItem("Visualization");

        // Winamp dodaci (kao u Winampu: Start/Stop plug-in, Select plug-in, Configure plug-in).
        _visualizationWindowItem = new ToolStripMenuItem(WithKey("Start/Stop plug-in", ShortcutAction.ToggleVisualizationWindow));
        _visualizationWindowItem.Click += (_, _) => ToggleVisualizationWindow();
        _visualizationPluginMenu = new ToolStripMenuItem("Select plug-in");
        _visualizationConfigureItem = new ToolStripMenuItem("Configure plug-in…");
        _visualizationConfigureItem.Click += (_, _) => ReportWinampVis(_winampVis.Configure());
        menu.DropDownItems.AddRange([_visualizationWindowItem, _visualizationPluginMenu, _visualizationConfigureItem, new ToolStripSeparator()]);

        // Mali displej u glavnom prozoru.
        foreach (var choice in VisualizationModeSetting.Instance.Choices)
        {
            var mode = (VisualizationMode)choice.Value;
            var item = new ToolStripMenuItem(choice.DisplayName) { Tag = mode };
            item.Click += (_, _) => _settings.Set(VisualizationModeSetting.Instance, mode);
            menu.DropDownItems.Add(item);
        }

        var options = new ToolStripMenuItem("Visualization options…");
        options.Click += (_, _) => _preferencesForm.Open(this, SettingGroups.Visualization.Id);
        menu.DropDownItems.AddRange([new ToolStripSeparator(), options]);
        return menu;
    }

    private void CycleVisualization() =>
        _settings.Set(VisualizationModeSetting.Instance, VisualizationSettings.Next(_settings.GetValue(VisualizationModeSetting.Instance)));

    private void ToggleVisualizationWindow()
    {
        if (_winampVis.IsRunning)
        {
            _winampVis.Stop();
        }
        else
        {
            ReportWinampVis(_winampVis.Start());
        }
    }

    // Spisak dodataka iz instaliranog Winampa; izbor se pamti, a dodatak koji radi se zamenjuje novim.
    private void UpdateVisualizationPluginMenu()
    {
        if (_visualizationPluginMenu is null)
        {
            return;
        }

        _visualizationPluginMenu.DropDownItems.Clear();
        var plugins = _winampVis.Plugins;
        var selected = _winampVis.SelectedPlugin;
        foreach (var plugin in plugins)
        {
            var item = new ToolStripMenuItem(plugin.Name) { Checked = plugin == selected };
            item.Click += (_, _) => SelectVisualizationPlugin(plugin.FileName);
            _visualizationPluginMenu.DropDownItems.Add(item);
        }

        if (plugins.Count == 0)
        {
            _visualizationPluginMenu.DropDownItems.Add(new ToolStripMenuItem(
                _winampVis.WinampDirectory is null ? WinampNotFoundText : NoWinampPluginsText) { Enabled = false });
        }

        _visualizationConfigureItem!.Enabled = plugins.Count > 0;
    }

    private void SelectVisualizationPlugin(string fileName)
    {
        var wasRunning = _winampVis.IsRunning;
        _settings.Set(VisualizationPluginSetting.Instance, fileName);
        if (wasRunning)
        {
            _winampVis.Stop();
            _restartWinampVis = true;
        }
        else
        {
            ReportWinampVis(_winampVis.Start());
        }
    }

    private void OnWinampVisRunningChanged()
    {
        if (!_winampVis.IsRunning && _restartWinampVis)
        {
            _restartWinampVis = false;
            ReportWinampVis(_winampVis.Start());
        }

        UpdateWindowLayout();
    }

    private void ReportWinampVis(WinampVisStartResult result)
    {
        var message = result switch
        {
            WinampVisStartResult.WinampNotFound => WinampNotFoundText,
            WinampVisStartResult.NoPlugins => NoWinampPluginsText,
            WinampVisStartResult.HostFailed => VisHostFailedText,
            _ => null,
        };

        if (message is not null)
        {
            ShowNotice(message);
        }
    }

    // Komande plejera koje Winamp dodatak šalje Winampu (npr. MilkDrop tasteri z, x, c, v, b).
    private void ExecuteWinampCommand(int command)
    {
        switch (command)
        {
            case WinampCommands.Previous:
                _player.Previous();
                break;
            case WinampCommands.Play:
                _player.Play();
                break;
            case WinampCommands.Pause:
                PlayerShortcuts.TogglePause(_player);
                break;
            case WinampCommands.Stop:
                _player.Stop();
                break;
            case WinampCommands.Next:
                _player.Next();
                break;
        }
    }

    // Queue je deo prozora plejliste: uključivanje otvara i plejlistu ako je skrivena, da bi se queue odmah video.
    private void ToggleQueue()
    {
        var show = !_settings.GetValue(ShowQueueSetting.Instance);
        _settings.Set(ShowQueueSetting.Instance, show);
        if (show && !_playlistForm.Visible)
        {
            _playlistForm.ShowBelow(this);
        }
    }

    private void ShowPreferences() => _preferencesForm.Open(this);

    private void ShowTransition() => _transitionForm.Open(this);

    // Vlasnik dijaloga je aktivan prozor: na celom ekranu to je prozor "Video", pa se dijalog vidi preko slike.
    private void SaveFile() => _ = _saver.SaveAsync(ActiveForm ?? this);

    private void ShowSaveNotice(string text)
    {
        ShowNotice(text);
        _video?.ShowNotice(text);
    }

    // Ctrl+Z: vraća poslednju izmenu plejlisti ili queue-a; natpis javlja da je vraćeno.
    private void Undo()
    {
        if (_player.Snapshot.CanUndo)
        {
            _player.Undo();
            ShowNotice(UndoneText);
        }
        else
        {
            ShowNotice(NothingToUndoText);
        }
    }

    // Prozor pretrage pripada glavnom (iznad njega je, minimizuje se i ostaje na vrhu sa njim).
    private void ShowSearch()
    {
        if (!Visible || WindowState == FormWindowState.Minimized)
        {
            BringToForeground();
        }

        _searchForm.Open(this);
    }

    private void ShowMenu(Point screen)
    {
        _doubleSizeItem.Checked = _isDoubleSize;
        _playlistItem.Checked = _playlistForm.Visible;
        _queueItem.Checked = _settings.GetValue(ShowQueueSetting.Instance);
        _visualizationWindowItem!.Checked = _winampVis.IsRunning;
        UpdateVisualizationPluginMenu();
        var visualizationMode = _settings.GetValue(VisualizationModeSetting.Instance);
        foreach (var item in _visualizationMenu.DropDownItems.OfType<ToolStripMenuItem>())
        {
            item.Checked = item.Tag is VisualizationMode mode && mode == visualizationMode;
        }

        _alwaysOnTopItem.Checked = TopMost;
        _muteItem.Checked = _player.Snapshot.IsMuted;
        _undoItem.Enabled = _player.Snapshot.CanUndo;
        _menu.Show(screen);
    }

    private void StartDrag(MainWindowPart part, int x)
    {
        _dragging = part;
        Capture = true;
        UpdateDrag(x);
    }

    // Glasnoća i balans važe odmah, dok se vuku; traka pozicije samo pomera klizač, a premotava kad se pusti.
    private void UpdateDrag(int x)
    {
        switch (_dragging)
        {
            case MainWindowPart.Volume:
                _dragFraction = SliderGeometry.GetFraction(MainWindowLayout.Volume, MainWindowLayout.VolumeThumb, x);
                _player.SetVolume((float)_dragFraction);
                break;
            case MainWindowPart.Balance:
                var balance = SliderGeometry.BalanceFromFraction(
                    SliderGeometry.GetFraction(MainWindowLayout.Balance, MainWindowLayout.BalanceThumb, x));
                _dragFraction = SliderGeometry.FractionFromBalance(balance);
                _player.SetBalance(balance);
                break;
            case MainWindowPart.PositionBar:
                _dragFraction = SliderGeometry.GetFraction(MainWindowLayout.PositionBar, MainWindowLayout.PositionThumb, x);
                break;
        }
    }

    private void Activate(MainWindowPart part)
    {
        switch (part)
        {
            case MainWindowPart.MenuButton:
                var corner = MainWindowLayout.MenuButton;
                ShowMenu(PointToScreen(new Point(corner.Left * _zoom, corner.Bottom * _zoom)));
                break;
            case MainWindowPart.MinimizeButton:
                WindowState = FormWindowState.Minimized;
                break;
            case MainWindowPart.CloseButton:
                Close();
                break;
            case MainWindowPart.Previous:
                _player.Previous();
                break;
            case MainWindowPart.Play:
                _player.Play();
                break;
            case MainWindowPart.Pause:
                PlayerShortcuts.TogglePause(_player);
                break;
            case MainWindowPart.Stop:
                _player.Stop();
                break;
            case MainWindowPart.Next:
                _player.Next();
                break;
            case MainWindowPart.Eject:
                ShowSearch();
                break;
            case MainWindowPart.Shuffle:
                _player.SetShuffle(!_player.Snapshot.Modes.Shuffle);
                break;
            case MainWindowPart.Repeat:
                _player.SetRepeat(!_player.Snapshot.Modes.Repeat);
                break;
            case MainWindowPart.Playlist:
                TogglePlaylistWindow();
                break;
            case MainWindowPart.Transition:
                ShowTransition();
                break;
        }
    }

    private void ToggleMute() => _player.SetMuted(!_player.Snapshot.IsMuted);

    // "Uvek na vrhu" je podešavanje (vidi se i u Preferences); prozor ga primenjuje kad stigne obaveštenje o promeni.
    private void ToggleAlwaysOnTop() =>
        _settings.Set(AlwaysOnTopSetting.Instance, !_settings.GetValue(AlwaysOnTopSetting.Instance));

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        var onTop = e.Affects(AlwaysOnTopSetting.Instance);
        var font = e.Affects(WindowFontSetting.Instance);
        if ((!onTop && !font) || IsDisposed)
        {
            return;
        }

        void Apply()
        {
            if (IsDisposed)
            {
                return;
            }

            if (onTop)
            {
                ApplyAlwaysOnTop();
            }

            // Skin javlja promenu fonta, pa oba prozora mere tekst ponovo (OnSkinFontChanged, PlaylistForm).
            if (font)
            {
                _skin.SetFontFamily(InstalledFonts.Resolve(_settings.GetValue(WindowFontSetting.Instance)));
            }
        }

        if (InvokeRequired)
        {
            BeginInvoke(Apply);
        }
        else
        {
            Apply();
        }
    }

    // Dvoklik na fajl titlova u pretrazi: titl videa koji svira (natpis i na slici i u glavnom prozoru). Bez videa se
    // fajl otvara svojim programom, kao ranije.
    private bool LoadSubtitlesFromSearch(string path)
    {
        if (_video is not { CanLoadSubtitles: true } video)
        {
            return false;
        }

        _ = video.LoadSubtitlesAsync(path);
        ShowNotice(VideoText.FormatSubtitlesLoaded(path));
        return true;
    }

    // Natpis je u normalnoj veličini krupniji (zahtev korisnika: slova da se ne smanjuju bez Double size), koliko
    // dozvoljava polje natpisa; na Double size je font skina.
    private float TitleScale => _isDoubleSize ? 1f : NormalSizeTitleScale;

    // Slova plejliste su uvek veličine kao na Double size (zahtev korisnika).
    private int TextZoom => _baseZoom * DoubleSizeFactor;

    // Natpis se meri ponovo (širina za pokretni natpis zavisi od fonta).
    private void OnSkinFontChanged(object? sender, EventArgs e)
    {
        _title = string.Empty;
        _titleWidth = 0;
        Invalidate();
    }

    // Jedno podešavanje za sve prozore: glavni, plejlista i pretraga ovde, "Video" kroz svoj presenter. Dijalozi u
    // vlasništvu glavnog su iznad njega, pa ostaju na vrhu zajedno sa njim.
    private void ApplyAlwaysOnTop()
    {
        if (IsDisposed)
        {
            return;
        }

        var isOnTop = _settings.GetValue(AlwaysOnTopSetting.Instance);
        TopMost = isOnTop;
        _playlistForm.TopMost = isOnTop;
        _searchForm.TopMost = isOnTop;
        _preferencesForm.TopMost = isOnTop;
        _transitionForm.TopMost = isOnTop;
    }

    // Minimizovanje sakriva i prozore u vlasništvu glavnog, a vraćanje ih vraća, pa se prozor u tray skriva minimizovan.
    private void HideToTray()
    {
        WindowState = FormWindowState.Minimized;
        Hide();
    }

    private void HideMinimized()
    {
        if (!IsDisposed && WindowState == FormWindowState.Minimized)
        {
            Hide();
        }
    }

    private void UpdateTrayMenu()
    {
        var snapshot = _player.Snapshot;
        _trayPlayPauseItem.Text = TaskbarButtons.ShowsPause(snapshot.Status) ? PauseText : PlayText;
        _trayMuteItem.Checked = snapshot.IsMuted;
    }

    private void OnSleepTimerElapsed(object? sender, SleepTimerElapsedEventArgs e)
    {
        if (IsDisposed)
        {
            return;
        }

        if (_settings.GetValue(SleepTimerActionSetting.Instance) == SleepTimerAction.Exit)
        {
            // Posle obrade obaveštenja, da zatvaranje ne ide usred tuđeg posla na UI niti.
            BeginInvoke(ExitApplication);
        }
        else
        {
            ShowNotice(SleepTimerEndedText);
        }
    }

    // Druga instanca je ovom procesu dozvolila da izdigne prozor (AllowSetForegroundWindow), pa Activate uspeva i kad
    // je u fokusu bio drugi program. Minimizovan prozor se vraća (prozor plejliste ide sa njim, jer mu pripada).
    private void BringToForeground()
    {
        if (!Visible)
        {
            Show();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        Activate();
    }

    // Vraća novu glasnoću (snimak plejera je dobija tek kad kontroler obradi komandu).
    private float ChangeVolume(float delta)
    {
        var volume = Math.Clamp(_player.Snapshot.Volume + delta, 0f, 1f);
        _player.SetVolume(volume);
        return volume;
    }

    // Glasnoća menjana iz prozora "Video" (strelice, točkić) se vidi na slici, jer na celom ekranu traka nije uvek tu.
    private void ShowVolumeOnVideo(float volume)
    {
        if (_video is not null && _videoForm is not null && ActiveForm == _videoForm)
        {
            _video.ShowNotice(VideoText.FormatVolume(volume));
        }
    }

    private void OnPlayerStateChanged(object? sender, EventArgs e) => RefreshView();

    /// <summary>
    /// YouTube traži potvrdu "nisi bot" (odeljak 7: poruka korisniku). Sme da se pozove sa bilo koje niti; poruka ne
    /// blokira pozivaoca.
    /// </summary>
    public void ShowSignInRequired()
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        BeginInvoke(() =>
        {
            if (!IsDisposed)
            {
                UserMessages.ShowWarning(this, SignInRequiredText);
            }
        });
    }

    private void OnPausedAfterFailures(object? sender, PausedAfterFailuresEventArgs e)
    {
        if (IsDisposed)
        {
            return;
        }

        UserMessages.ShowWarning(this, ErrorText.PausedAfterFailures(e.FailureCount, UserMessages.LogsDirectory));
    }

    private void RefreshView()
    {
        if (IsDisposed)
        {
            return;
        }

        var snapshot = _player.Snapshot;

        // Naslov prozora (i trake zadataka) i opis ikone u tray-u: trenutna pesma.
        var windowTitle = snapshot.Track is { } track ? TrackRowText.GetName(track) + WindowTitleSeparator + ProductTitle : ProductTitle;
        if (!string.Equals(Text, windowTitle, StringComparison.Ordinal))
        {
            Text = windowTitle;
            _trayIcon.Text = windowTitle;
        }

        _taskbarButtons?.Update(TaskbarButtons.ShowsPause(snapshot.Status));

        var state = BuildState(snapshot);
        if (state != _drawn)
        {
            // Kad se promeni samo vizuelizacija, ponovo se iscrtava samo njen displej.
            var onlyVisualization = _drawn is not null && state with { Visualization = _drawn.Visualization } == _drawn;
            _drawn = state;
            if (onlyVisualization)
            {
                var bounds = MainWindowLayout.Visualization;
                Invalidate(new Rectangle(bounds.X * _zoom, bounds.Y * _zoom, bounds.Width * _zoom, bounds.Height * _zoom));
            }
            else
            {
                Invalidate();
            }
        }
    }

    private MainWindowState BuildState(PlayerSnapshot snapshot)
    {
        var now = _clock.Elapsed;
        if (_notice is not null && now >= _noticeUntil)
        {
            _notice = null;
        }

        var title = GetDragTitle(snapshot) ?? _notice ?? _busyNotice ?? GetTrackTitle(snapshot);
        if (!string.Equals(title, _title, StringComparison.Ordinal))
        {
            _title = title;
            _titleShownAt = now;
            _titleWidth = _skin.MeasureTitle(_measureGraphics, title);
        }

        // Vrednost slajdera koji se vuče i obaveštenje stoje mirno, ne klize.
        var titleOffset = _dragging == MainWindowPart.None && _notice is null && _busyNotice is null
            ? Marquee.GetOffset(_titleWidth * TitleScale, MainWindowLayout.TitleText.Width, now - _titleShownAt)
            : 0;

        return new MainWindowState
        {
            Status = snapshot.Status,
            Time = GetTime(snapshot, now),
            Title = title,
            TitleOffset = titleOffset,
            TitleScale = TitleScale,
            VolumeFraction = _dragging == MainWindowPart.Volume ? _dragFraction : snapshot.Volume,
            BalanceFraction = _dragging == MainWindowPart.Balance ? _dragFraction : SliderGeometry.FractionFromBalance(snapshot.Balance),
            PositionFraction = _dragging == MainWindowPart.PositionBar
                ? _dragFraction
                : snapshot.CanSeek ? SliderGeometry.PositionFraction(snapshot.Position, snapshot.Duration) : null,
            TransitionWeights = TransitionText.FormatWeights(snapshot, TransitionText.ShortNameLength),
            TransitionClock = TransitionText.FormatShortClock(snapshot.Transition.Elapsed, snapshot.Transition.Duration),
            TransitionPaused = snapshot.Transition.IsPaused,
            Shuffle = snapshot.Modes.Shuffle,
            Repeat = snapshot.Modes.Repeat,
            PlaylistVisible = _playlistForm.Visible,
            Muted = snapshot.IsMuted,
            PressedPart = _dragging != MainWindowPart.None
                ? _dragging
                : _isPressedOver ? _pressed : MainWindowPart.None,
            IsActive = _isActive,
            Visualization = _visualization.Update(now),
        };
    }

    // Dok se vuče traka pozicije, LCD pokazuje cilj; kad ništa ne svira, LCD je prazan; u pauzi vreme trepće.
    private LcdTimeText? GetTime(PlayerSnapshot snapshot, TimeSpan now)
    {
        if (_dragging == MainWindowPart.PositionBar && snapshot.Duration is { } duration)
        {
            return LcdTime.Format(duration * _dragFraction, duration, _timeMode);
        }

        if (snapshot.Track is null || snapshot.Status == PlayerStatus.Stopped)
        {
            return null;
        }

        var isBlinkedOff = snapshot.Status == PlayerStatus.Paused
            && (long)(now.TotalMilliseconds / BlinkIntervalMilliseconds) % 2 == 1;

        return isBlinkedOff ? null : LcdTime.Format(snapshot.Position, snapshot.Duration, _timeMode);
    }

    private string? GetDragTitle(PlayerSnapshot snapshot) => _dragging switch
    {
        MainWindowPart.Volume => string.Format(CultureInfo.CurrentCulture, VolumeFormat, ToPercent(_dragFraction)),
        MainWindowPart.Balance => GetBalanceText(SliderGeometry.BalanceFromFraction(_dragFraction)),
        MainWindowPart.PositionBar when snapshot.Duration is { } duration => string.Format(
            CultureInfo.CurrentCulture,
            SeekFormat,
            LcdTime.FormatDuration(duration * _dragFraction),
            LcdTime.FormatDuration(duration),
            ToPercent(_dragFraction)),
        _ => null,
    };
}
