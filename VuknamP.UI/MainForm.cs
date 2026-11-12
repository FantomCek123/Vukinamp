using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using VuknamP.Core.Settings;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Player;
using VuknamP.Playback.Settings;
using VuknamP.UI.MainWindow;
using VuknamP.UI.Skins;

namespace VuknamP.UI;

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
/// prebacuje proteklo i preostalo vreme. Pozadina i naslovna traka pomeraju prozor; desni klik otvara meni.
/// Tastatura: Z, X, C, V, B (Prev, Play, Pause, Stop, Next), L (Dodaj), strelice levo i desno (premotavanje za
/// podešen korak), gore i dole (glasnoća), Ctrl+D (dvostruka veličina).
/// </para>
/// </remarks>
internal sealed class MainForm : Form
{
    private const string ProductTitle = "VuknamP";
    private const string WindowTitleSeparator = " - ";
    private const string ArtistSeparator = " - ";
    private const string AddMenuText = "Dodaj fajlove ili folder…";
    private const string AddShortcutText = "L";
    private const string ClearMenuText = "Obriši sve";
    private const string DoubleSizeMenuText = "Dvostruka veličina";
    private const string DoubleSizeShortcutText = "Ctrl+D";
    private const string ExitMenuText = "Izlaz";
    private const string MessageCaption = "VuknamP";
    private const string BalanceCenterText = "Balans: centar";

    // Osvežavanje oko 30 puta u sekundi, kao snimak plejera; treptanje vremena u pauzi.
    private const int RefreshIntervalMilliseconds = 33;
    private const int BlinkIntervalMilliseconds = 500;

    // Uvećanje: ceo broj piksela ekrana po pikselu skina, po 96 DPI.
    private const int DpiPerZoomStep = 96;

    private const float VolumeStep = 0.05f;
    private const int Percent = 100;

    // Windows poruke, odgovori na WM_NCHITTEST i stilovi prozora.
    private const int WmNcHitTest = 0x0084;
    private const int WmContextMenu = 0x007B;
    private const int HtClient = 1;
    private const int HtCaption = 2;
    private const int WsMinimizeBox = 0x00020000;
    private const int WsSysMenu = 0x00080000;
    private const int LowWordMask = 0xFFFF;
    private const int HighWordShift = 16;

    private static readonly CompositeFormat DurationTitleFormat = CompositeFormat.Parse("{0} ({1})");
    private static readonly CompositeFormat VolumeFormat = CompositeFormat.Parse("Glasnoća: {0}%");
    private static readonly CompositeFormat BalanceLeftFormat = CompositeFormat.Parse("Balans: {0}% levo");
    private static readonly CompositeFormat BalanceRightFormat = CompositeFormat.Parse("Balans: {0}% desno");
    private static readonly CompositeFormat SeekFormat = CompositeFormat.Parse("Premotavanje: {0} / {1} ({2}%)");
    private static readonly CompositeFormat FailuresFormat =
        CompositeFormat.Parse("Plejer je pauziran: {0} pesama zaredom nije moglo da se pusti. Proveri fajlove, pa pritisni Play.");

    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly ISkin _skin;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _doubleSizeItem;
    private readonly Bitmap _measureBitmap = new(1, 1);
    private readonly Graphics _measureGraphics;
    private readonly int _baseZoom;

    private int _zoom;
    private bool _isDoubleSize = true;
    private bool _isActive = true;
    private bool _isPicking;
    private MainWindowState? _drawn;
    private LcdTimeMode _timeMode = LcdTimeMode.Elapsed;

    // Dugme pritisnuto mišem i da li je miš još iznad njega.
    private MainWindowPart _pressed;
    private bool _isPressedOver;

    // Slajder ili traka pozicije koja se vuče, i položaj klizača.
    private MainWindowPart _dragging;
    private double _dragFraction;

    // Pokretni natpis: tekst, kad je prikazan i njegova širina.
    private string _title = string.Empty;
    private TimeSpan _titleShownAt;
    private float _titleWidth;

    public MainForm(IPlayer player, ISettings settings, ISkin skin)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(skin);

        _player = player;
        _settings = settings;
        _skin = skin;
        _measureGraphics = Graphics.FromImage(_measureBitmap);
        _measureGraphics.TextRenderingHint = TextRenderingHint.AntiAlias;

        Text = ProductTitle;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        _baseZoom = Math.Max(1, DeviceDpi / DpiPerZoomStep);
        ApplyZoom();

        var add = new ToolStripMenuItem(AddMenuText) { ShortcutKeyDisplayString = AddShortcutText };
        add.Click += (_, _) => AddTracks();
        var clear = new ToolStripMenuItem(ClearMenuText);
        clear.Click += (_, _) => _player.ClearAll();
        _doubleSizeItem = new ToolStripMenuItem(DoubleSizeMenuText) { ShortcutKeyDisplayString = DoubleSizeShortcutText };
        _doubleSizeItem.Click += (_, _) => ToggleDoubleSize();
        var exit = new ToolStripMenuItem(ExitMenuText);
        exit.Click += (_, _) => Close();

        _menu = new ContextMenuStrip();
        _menu.Items.AddRange([add, clear, new ToolStripSeparator(), _doubleSizeItem, new ToolStripSeparator(), exit]);

        _refreshTimer = new System.Windows.Forms.Timer { Interval = RefreshIntervalMilliseconds };
        _refreshTimer.Tick += (_, _) => RefreshView();
        _refreshTimer.Start();

        _player.StateChanged += OnPlayerStateChanged;
        _player.PausedAfterFailures += OnPausedAfterFailures;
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _player.StateChanged -= OnPlayerStateChanged;
            _player.PausedAfterFailures -= OnPausedAfterFailures;
            _refreshTimer.Dispose();
            _menu.Dispose();
            _measureGraphics.Dispose();
            _measureBitmap.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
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
        }

        base.WndProc(ref m);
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

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDown(e);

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

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Z:
                _player.Previous();
                break;
            case Keys.X:
                _player.Play();
                break;
            case Keys.C:
                TogglePause();
                break;
            case Keys.V:
                _player.Stop();
                break;
            case Keys.B:
                _player.Next();
                break;
            case Keys.L:
                AddTracks();
                break;
            case Keys.Left:
                _player.SeekBy(-_settings.GetSeekStep());
                break;
            case Keys.Right:
                _player.SeekBy(_settings.GetSeekStep());
                break;
            case Keys.Up:
                ChangeVolume(VolumeStep);
                break;
            case Keys.Down:
                ChangeVolume(-VolumeStep);
                break;
            case Keys.Control | Keys.D:
                ToggleDoubleSize();
                break;
            default:
                return base.ProcessCmdKey(ref msg, keyData);
        }

        return true;
    }

    private static Point ToScreenPoint(IntPtr lParam)
    {
        var value = lParam.ToInt64();
        return new Point(unchecked((short)(value & LowWordMask)), unchecked((short)((value >> HighWordShift) & LowWordMask)));
    }

    private static string GetTrackTitle(PlayerSnapshot snapshot)
    {
        if (snapshot.Track is not { } track)
        {
            return ProductTitle;
        }

        var name = track.Artist.Length > 0 && track.Title.Length > 0
            ? track.Artist + ArtistSeparator + track.Title
            : track.DisplayTitle;

        return snapshot.Duration is { } duration && duration > TimeSpan.Zero
            ? string.Format(CultureInfo.CurrentCulture, DurationTitleFormat, name, LcdTime.FormatDuration(duration))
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

    private void ApplyZoom()
    {
        _zoom = _baseZoom * (_isDoubleSize ? 2 : 1);
        ClientSize = new Size(MainWindowLayout.Size.Width * _zoom, MainWindowLayout.Size.Height * _zoom);
        Invalidate();
    }

    private void ToggleDoubleSize()
    {
        _isDoubleSize = !_isDoubleSize;
        ApplyZoom();
    }

    private void ShowMenu(Point screen)
    {
        _doubleSizeItem.Checked = _isDoubleSize;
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
                TogglePause();
                break;
            case MainWindowPart.Stop:
                _player.Stop();
                break;
            case MainWindowPart.Next:
                _player.Next();
                break;
            case MainWindowPart.Eject:
                AddTracks();
                break;
            case MainWindowPart.Shuffle:
                _player.SetShuffle(!_player.Snapshot.Modes.Shuffle);
                break;
            case MainWindowPart.Repeat:
                _player.SetRepeat(!_player.Snapshot.Modes.Repeat);
                break;
        }
    }

    // Pause kao u Winampu: pauzira pesmu koja svira, a pauziranu nastavlja.
    private void TogglePause()
    {
        switch (_player.Snapshot.Status)
        {
            case PlayerStatus.Playing:
                _player.Pause();
                break;
            case PlayerStatus.Paused:
                _player.Play();
                break;
        }
    }

    private void ChangeVolume(float delta) =>
        _player.SetVolume(Math.Clamp(_player.Snapshot.Volume + delta, 0f, 1f));

    /// <summary>"Dodaj…": pesme idu na kraj liste i ne prekidaju ono što svira; ako ništa ne svira, puštanje kreće.</summary>
    private async void AddTracks()
    {
        if (_isPicking)
        {
            return;
        }

        _isPicking = true;
        try
        {
            var tracks = await TrackPicker.PickAsync(this);
            if (tracks.Count == 0 || IsDisposed)
            {
                return;
            }

            // Sve pesme idu u jednu plejlistu dok ne dođe prozor plejliste (korak 18).
            var snapshot = _player.Snapshot;
            if (snapshot.Playlists.IsEmpty)
            {
                return;
            }

            _player.AddTracks(snapshot.Playlists[0].Id, tracks);
            if (snapshot.Status == PlayerStatus.Stopped)
            {
                _player.Play();
            }
        }
        finally
        {
            _isPicking = false;
        }
    }

    private void OnPlayerStateChanged(object? sender, EventArgs e) => RefreshView();

    private void OnPausedAfterFailures(object? sender, PausedAfterFailuresEventArgs e)
    {
        if (IsDisposed)
        {
            return;
        }

        MessageBox.Show(
            this,
            string.Format(CultureInfo.CurrentCulture, FailuresFormat, e.FailureCount),
            MessageCaption,
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private void RefreshView()
    {
        if (IsDisposed)
        {
            return;
        }

        var snapshot = _player.Snapshot;

        var windowTitle = snapshot.Track is { } track ? track.DisplayTitle + WindowTitleSeparator + ProductTitle : ProductTitle;
        if (!string.Equals(Text, windowTitle, StringComparison.Ordinal))
        {
            Text = windowTitle;
        }

        var state = BuildState(snapshot);
        if (state != _drawn)
        {
            _drawn = state;
            Invalidate();
        }
    }

    private MainWindowState BuildState(PlayerSnapshot snapshot)
    {
        var now = _clock.Elapsed;

        var title = GetDragTitle(snapshot) ?? GetTrackTitle(snapshot);
        if (!string.Equals(title, _title, StringComparison.Ordinal))
        {
            _title = title;
            _titleShownAt = now;
            _titleWidth = _skin.MeasureTitle(_measureGraphics, title);
        }

        // Vrednost slajdera koji se vuče stoji mirno, ne klizi.
        var titleOffset = _dragging == MainWindowPart.None
            ? Marquee.GetOffset(_titleWidth, MainWindowLayout.TitleText.Width, now - _titleShownAt)
            : 0;

        return new MainWindowState
        {
            Status = snapshot.Status,
            Time = GetTime(snapshot, now),
            Title = title,
            TitleOffset = titleOffset,
            VolumeFraction = _dragging == MainWindowPart.Volume ? _dragFraction : snapshot.Volume,
            BalanceFraction = _dragging == MainWindowPart.Balance ? _dragFraction : SliderGeometry.FractionFromBalance(snapshot.Balance),
            PositionFraction = _dragging == MainWindowPart.PositionBar
                ? _dragFraction
                : snapshot.CanSeek ? SliderGeometry.PositionFraction(snapshot.Position, snapshot.Duration) : null,
            Shuffle = snapshot.Modes.Shuffle,
            Repeat = snapshot.Modes.Repeat,
            PressedPart = _dragging != MainWindowPart.None
                ? _dragging
                : _isPressedOver ? _pressed : MainWindowPart.None,
            IsActive = _isActive,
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
