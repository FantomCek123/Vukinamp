using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using VukinamP.Playback.Player;
using VukinamP.UI.MainWindow;
using VukinamP.UI.Settings;
using VukinamP.UI.Shell;
using VukinamP.UI.Shortcuts;
using VukinamP.UI.Skins;
using VukinamP.UI.Windows;
using VukinamP.Video.Frames;
using VukinamP.Video.Subtitles;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Prozor "Video", nacrtan kroz skin kao prozor plejliste (bez sistemskog okvira): naslovna traka, slika u svom odnosu
/// stranica sa crnim trakama, i uska donja traka sa dugmadima Fullscreen, 1×, 2× i menijem i opisom snimka. Za pesmu
/// bez slike tamna pozadina sa nazivom pesme. Zatvaranje ga samo sakriva (<see cref="Dismissed"/>).
/// </summary>
/// <remarks>
/// <para>
/// Slika se crta preko GDI-ja (<c>StretchDIBits</c>) pravo iz niza piksela dekodera, u bafer (zbog natpisa preko slike),
/// pa na ekran; ponovo samo kad stigne nova slika, promeni se veličina ili natpis. Pri crossfade-u stara slika bledi
/// preko nove (<see cref="ShowOverlay"/>).
/// </para>
/// <para>
/// Ceo ekran (<see cref="ToggleFullscreen"/>): prozor bez okvira preko celog monitora na kome je. Kad se miš pomeri,
/// dole se pojavi traka sa komandama, a posle 3 s bez pomeranja traka i kursor nestanu (<see cref="ControlBarVisibility"/>).
/// Prozor ima jednu veličinu (<see cref="WindowSize"/>, pored glavnog prozora) ili ceo ekran; lepi se za ostale prozore
/// i ivice ekrana. Prečice idu glavnom prozoru.
/// </para>
/// </remarks>
public sealed class VideoForm : Form
{
    private const string WindowTitle = "Video";
    private const string TitleSeparator = " - ";
    private const int WsMinimizeBox = 0x00020000;
    private const int WsSysMenu = 0x00080000;
    private const string Caption = "VIDEO";
    private const int ReferenceDpi = 96;
    private const float TitleFontSize = 11f;
    private const string TimeSeparator = " / ";

    // Osvežavanje trake sa komandama i natpisa (skrivanje posle roka) dok su potrebni.
    private const int UiIntervalMilliseconds = 50;

    // Natpis na slici: veličina slova po visini slike, granice, razmak od ivice i debljina obruba.
    private const int OsdHeightDivisor = 18;
    private const int OsdMinFontPixels = 12;
    private const int OsdMaxFontPixels = 42;
    private const int OsdMarginDivisor = 2;
    private const int OsdOutline = 2;

    // Titlovi: pri 100% slova su 1/20 visine slike (najmanje 10 px), obrub 1/8 veličine slova.
    private const int SubtitleHeightDivisor = 20;
    private const int SubtitleMinFontPixels = 10;
    private const int PercentScale = 100;
    private const float SubtitleOutlineDivisor = 8f;
    private const float SubtitleMinOutline = 2f;
    private const int SubtitleOutlineAlpha = 230;
    private const float SubtitleThinOutlineDivisor = 14f;
    private const float SubtitleThickOutlineDivisor = 5f;
    private const float SubtitleMinThickOutline = 3f;
    private const int SubtitleShadowAlpha = 150;
    private const float SubtitleShadowDivisor = 14f;
    private const float SubtitleMinShadowOffset = 2f;
    private const int SubtitleBackgroundAlpha = 150;
    private const float SubtitleBackgroundPaddingDivisor = 4f;

    // Windows poruke i odgovori na WM_NCHITTEST.
    private const int WmNcHitTest = 0x0084;
    private const int WmContextMenu = 0x007B;
    private const int HtClient = 1;
    private const int HtCaption = 2;
    private const int LowWordMask = 0xFFFF;
    private const int HighWordShift = 16;

    private static readonly Size DefaultVideoSize = new(480, 270);
    private static readonly Color VideoBackground = Color.Black;
    private static readonly Color TitleBackground = Color.FromArgb(16, 16, 24);
    private static readonly Color TitleForeground = Color.FromArgb(0, 226, 0);
    private static readonly Color OsdText = Color.White;
    private static readonly Color OsdOutlineColor = Color.Black;

    private const TextFormatFlags TitleFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
        | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

    private const TextFormatFlags OsdFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine
        | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

    private readonly ISkin _skin;
    private readonly Func<ShortcutAction, bool> _executeShortcut;
    private readonly Font _titleFont;
    private readonly Icon _icon;
    private readonly VideoFramePainter _painter = new();
    private readonly BufferedGraphicsContext _buffers = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer _uiTimer;
    private readonly HoverToolTip _toolTip;
    private readonly VideoOsd _osd = new();
    private readonly ControlBarVisibility _barVisibility = new();

    private int _zoom;
    private VideoFrame? _frame;
    private double _aspectRatio;
    private VideoFrame? _overlay;
    private double _overlayAspect;
    private double _overlayOpacity;
    private string _trackName = string.Empty;
    private string _info = string.Empty;
    private bool _isPlaced;
    private bool _isActive = true;
    private bool _osdAtTop;
    private bool _showControls = true;
    private string? _drawnOsd;
    private Font? _osdFont;
    private int _osdFontPixels;

    // Titl koji se sada vidi i njegov obris (pravi se ponovo samo kad se promene tekst, mesto, veličina ili font).
    private string? _subtitle;
    private SubtitleStyle _subtitleStyle = SubtitleStyle.Default;
    private GraphicsPath? _subtitlePath;
    private SubtitleLayoutKey _subtitleKey;

    // Pritisnuto dugme okvira (u prozoru) i da li je miš još iznad njega.
    private VideoWindowPart _pressed;
    private bool _isPressedOver;

    // Ceo ekran: granice prozora pre ulaska, traka sa komandama i kursor.
    private bool _isFullscreen;
    private Rectangle _windowedBounds;
    private VideoControlState _controls = VideoControlState.Empty;
    private bool _isBarShown;
    private bool _isCursorHidden;
    private bool _isBarHovered;
    private Point _lastMouse = new(int.MinValue, int.MinValue);
    private VideoControlPart _barPressed;
    private bool _isBarPressedOver;
    private VideoControlPart _barDragging;
    private double _dragFraction;

    /// <param name="skin">Crta okvir prozora i traku sa komandama.</param>
    /// <param name="executeShortcut">Izvršava prečicu (glavni prozor); vraća da li je izvršena.</param>
    /// <param name="zoom">Uvećanje okvira (kao glavni prozor i plejlista).</param>
    public VideoForm(ISkin skin, Func<ShortcutAction, bool> executeShortcut, int zoom = 1)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(executeShortcut);
        ArgumentOutOfRangeException.ThrowIfLessThan(zoom, 1);

        _skin = skin;
        _executeShortcut = executeShortcut;
        _zoom = zoom;

        // Svoje dugme na traci zadataka, da prozor može da se minimizuje i vrati kao svaki video plejer.
        Text = WindowTitle;
        _icon = AppIcon.Load();
        Icon = _icon;
        ShowInTaskbar = true;
        ShowIcon = true;
        MinimizeBox = true;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        BackColor = VideoBackground;
        _titleFont = new Font(FontFamily.GenericSansSerif, TitleFontSize);
        ClientSize = WindowSize;

        // Sve crta OnPaint (u bafer), bez brisanja pozadine, pa ne treperi.
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = false;

        _toolTip = new HoverToolTip(this);
        _uiTimer = new System.Windows.Forms.Timer { Interval = UiIntervalMilliseconds };
        _uiTimer.Tick += (_, _) => OnUiTick();

        // Fajl titlova prevučen na sliku (iz Explorera ili pretrage) postaje titl videa koji svira.
        AllowDrop = true;
    }

    /// <summary>Na sliku je prevučen fajl titlova (<c>.srt</c>, <c>.vtt</c>); argument je njegova putanja.</summary>
    public event EventHandler<string>? SubtitleFileDropped;

    /// <summary>Korisnik je zatvorio prozor (dugme, Alt+F4); prozor je sakriven.</summary>
    public event EventHandler? Dismissed;

    /// <summary>Treba otvoriti meni prozora (desni klik ili dugme menija).</summary>
    public event EventHandler<VideoMenuEventArgs>? MenuRequested;

    /// <summary>Premotavanje sa trake na celom ekranu: udeo trajanja pesme (0–1).</summary>
    public event EventHandler<VideoValueEventArgs>? SeekRequested;

    /// <summary>Glasnoća sa trake na celom ekranu (0–1), dok se klizač vuče.</summary>
    public event EventHandler<VideoValueEventArgs>? VolumeRequested;

    /// <summary>Prozor je ušao na ceo ekran ili izašao sa njega.</summary>
    public event EventHandler? FullscreenChanged;

    /// <summary>Slika koja se prikazuje; null je naziv pesme na tamnoj pozadini.</summary>
    public VideoFrame? Frame => _frame;

    /// <summary>Stara slika koja bledi pri crossfade-u; null kad pretapanja nema.</summary>
    public VideoFrame? Overlay => _overlay;

    /// <summary>Neprozirnost stare slike pri crossfade-u (0–1).</summary>
    public double OverlayOpacity => _overlay is null ? 0 : _overlayOpacity;

    public bool IsFullscreen => _isFullscreen;

    /// <summary>Da li se na celom ekranu sada vidi traka sa komandama.</summary>
    public bool IsControlBarShown => _isBarShown;

    /// <summary>Natpis koji se sada vidi na slici; null kad ga nema.</summary>
    public string? OsdMessage => _osd.GetText(_clock.Elapsed);

    /// <summary>
    /// Položaj i veličina za sesiju (u prozoru, i dok je ceo ekran ili je prozor minimizovan); null dok prozor nije
    /// otvoren ni vraćen.
    /// </summary>
    public Rectangle? SavedBounds
    {
        get
        {
            if (!_isPlaced)
            {
                return null;
            }

            if (_isFullscreen)
            {
                return _windowedBounds;
            }

            return WindowState == FormWindowState.Minimized ? RestoreBounds : Bounds;
        }
    }

    /// <summary>Da li se slika vidi (prozor je otvoren i nije minimizovan); inače nema smisla dekodovati.</summary>
    public bool IsPictureVisible => Visible && WindowState != FormWindowState.Minimized;

    public bool IsMinimized => WindowState == FormWindowState.Minimized;

    // Prozor bez okvira i dalje može da se minimizuje i vrati klikom na dugme na traci zadataka.
    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.Style |= WsMinimizeBox | WsSysMenu;
            return parameters;
        }
    }

    /// <summary>Minimizovan prozor se vraća i aktivira (Alt+V, nova pesma kad korisnik to traži).</summary>
    public void RestoreWindow()
    {
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        Activate();
    }

    /// <summary>Naziv pesme za prikaz bez slike.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string TrackName
    {
        get => _trackName;
        set
        {
            value ??= string.Empty;
            if (value == _trackName)
            {
                return;
            }

            _trackName = value;
            Text = value.Length == 0 ? WindowTitle : value + TitleSeparator + WindowTitle;
            if (_frame is null)
            {
                Invalidate();
            }
        }
    }

    /// <summary>Opis snimka u donjoj traci (kodek, rezolucija, slika/s); prazno bez slike.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string InfoText
    {
        get => _info;
        set
        {
            value ??= string.Empty;
            if (value != _info)
            {
                _info = value;
                Invalidate();
            }
        }
    }

    /// <summary>Uvećanje okvira (Ctrl+D u glavnom prozoru).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Zoom
    {
        get => _zoom;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            if (value == _zoom)
            {
                return;
            }

            _zoom = value;

            // Okvir se uvećao ili smanjio (Ctrl+D), a prostor za sliku ostaje isti.
            if (_isFullscreen)
            {
                _windowedBounds.Size = WindowSize;
            }
            else
            {
                ClientSize = WindowSize;
            }

            Invalidate();
        }
    }

    /// <summary>Natpis na slici gore (inače dole).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool OsdAtTop
    {
        get => _osdAtTop;
        set
        {
            if (value != _osdAtTop)
            {
                _osdAtTop = value;
                Invalidate();
            }
        }
    }

    /// <summary>Traka sa komandama na celom ekranu (podešavanje); bez nje se na pomeranje miša vidi samo kursor.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowFullscreenControls
    {
        get => _showControls;
        set
        {
            if (value != _showControls)
            {
                _showControls = value;
                UpdateBarVisibility();
            }
        }
    }

    private int ChromeHeight => VideoWindowLayout.ChromeHeight * _zoom;

    private int BarZoom => Math.Max(2, DeviceDpi / ReferenceDpi * 2);

    /// <summary>
    /// Nova slika (ili null: naziv pesme). Ista slika se ne crta ponovo.
    /// </summary>
    /// <param name="frame">Slika iz dekodera; važi do sledećeg poziva.</param>
    /// <param name="aspectRatio">Odnos stranica za prikaz (širina / visina); nula ili manje: slika popunjava prostor.</param>
    public void ShowFrame(VideoFrame? frame, double aspectRatio)
    {
        if (ReferenceEquals(frame, _frame) && aspectRatio.Equals(_aspectRatio))
        {
            return;
        }

        _frame = frame;
        _aspectRatio = aspectRatio;
        Invalidate();
    }

    /// <summary>Stara slika preko nove pri crossfade-u, sa neprozirnošću <paramref name="opacity"/>; null je uklanja.</summary>
    public void ShowOverlay(VideoFrame? frame, double aspectRatio, double opacity)
    {
        if (frame is null || opacity <= 0)
        {
            if (_overlay is not null)
            {
                _overlay = null;
                Invalidate();
            }

            return;
        }

        if (ReferenceEquals(frame, _overlay) && aspectRatio.Equals(_overlayAspect) && opacity.Equals(_overlayOpacity))
        {
            return;
        }

        _overlay = frame;
        _overlayAspect = aspectRatio;
        _overlayOpacity = opacity;
        Invalidate();
    }

    /// <summary>Titl koji se sada vidi; null kad ga nema.</summary>
    public string? Subtitle => _subtitle;

    /// <summary>Font, veličina i boja titlova (podešavanja strane "Subtitles").</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SubtitleStyle SubtitleStyle
    {
        get => _subtitleStyle;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value != _subtitleStyle)
            {
                _subtitleStyle = value;
                Invalidate();
            }
        }
    }

    /// <summary>Titl za trenutak koji se vidi (redovi odvojeni sa <c>\n</c>); null ga sklanja.</summary>
    public void ShowSubtitle(string? text)
    {
        if (string.Equals(text, _subtitle, StringComparison.Ordinal))
        {
            return;
        }

        _subtitle = text;
        Invalidate();
    }

    /// <summary>Natpis na slici (naziv pesme, obaveštenje) tokom <paramref name="duration"/>.</summary>
    public void ShowOsd(string text, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(text);

        _osd.Show(text, _clock.Elapsed, duration);
        Invalidate();
        UpdateUiTimer();
    }

    /// <summary>Stanje plejera za traku na celom ekranu.</summary>
    public void UpdateControls(VideoControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (state == _controls)
        {
            return;
        }

        _controls = state;
        if (_isBarShown)
        {
            Invalidate(BarBounds);
        }
    }

    /// <summary>Prikazuje prozor; prvi put desno od glavnog prozora.</summary>
    public void ShowWindow(Form owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (!_isPlaced)
        {
            Location = VideoLayout.PlaceNextTo(owner.Bounds, Size, Screen.FromControl(owner).WorkingArea);
            _isPlaced = true;
        }

        if (!Visible)
        {
            Show(owner);
        }
    }

    /// <summary>Zapamćen položaj (pikseli ekrana); posle ovoga <see cref="ShowWindow"/> ne pomera prozor. Veličina je stalna.</summary>
    public void RestoreLocation(Point location)
    {
        Location = location;
        _isPlaced = true;
    }

    public void ToggleFullscreen()
    {
        if (_isFullscreen)
        {
            ExitFullscreen();
        }
        else
        {
            EnterFullscreen();
        }
    }

    /// <summary>Ceo ekran na monitoru na kome je prozor.</summary>
    public void EnterFullscreen()
    {
        if (_isFullscreen || !Visible || IsMinimized)
        {
            return;
        }

        _windowedBounds = Bounds;
        _isPlaced = true;
        _isFullscreen = true;
        _toolTip.Hide();
        Bounds = Screen.FromControl(this).Bounds;
        Activate();

        // Traka se kratko pokaže, da se vidi kako se vraća.
        _barVisibility.NoteMouseMoved(_clock.Elapsed);
        UpdateBarVisibility();
        UpdateUiTimer();
        Invalidate();
        FullscreenChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ExitFullscreen()
    {
        if (!_isFullscreen)
        {
            return;
        }

        _isFullscreen = false;
        _barDragging = VideoControlPart.None;
        _barPressed = VideoControlPart.None;
        _barVisibility.Hide();
        SetCursorHidden(false);
        _isBarShown = false;
        Bounds = _windowedBounds;
        UpdateUiTimer();
        Invalidate();
        FullscreenChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SetCursorHidden(false);
            _uiTimer.Dispose();
            _toolTip.Dispose();
            _titleFont.Dispose();
            _icon.Dispose();
            _osdFont?.Dispose();
            _subtitlePath?.Dispose();
            _painter.Dispose();
            _buffers.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnDragOver(DragEventArgs drgevent)
    {
        ArgumentNullException.ThrowIfNull(drgevent);
        base.OnDragOver(drgevent);
        drgevent.Effect = FindSubtitleFile(drgevent.Data) is null ? DragDropEffects.None : DragDropEffects.Copy;
    }

    protected override void OnDragDrop(DragEventArgs drgevent)
    {
        ArgumentNullException.ThrowIfNull(drgevent);
        base.OnDragDrop(drgevent);

        if (FindSubtitleFile(drgevent.Data) is { } path)
        {
            SubtitleFileDropped?.Invoke(this, path);
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        _executeShortcut(ShortcutCatalog.Find(keyData, ShortcutScope.VideoWindow)) || base.ProcessCmdKey(ref msg, keyData);

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WmNcHitTest:
                base.WndProc(ref m);
                if (m.Result == HtClient && !_isFullscreen)
                {
                    m.Result = GetHitTestResult(PointToClient(ToScreenPoint(m.LParam)));
                }

                return;

            case WmContextMenu:
                // Sa tastature (Shift+F10) stiže −1, pa meni ide u ugao slike.
                var screen = m.LParam == new IntPtr(-1) ? PointToScreen(new Point(0, VideoArea.Top)) : ToScreenPoint(m.LParam);
                MenuRequested?.Invoke(this, new VideoMenuEventArgs(screen));
                return;

            case MovingRect.WmMoving when !_isFullscreen:
                // Lepljenje za ostale prozore programa i ivice ekrana dok se prozor vuče.
                var moving = MovingRect.Read(m.LParam);
                MovingRect.Write(m.LParam, WindowSnap.Snap(moving, GetSnapTargets(), Screen.FromRectangle(moving).WorkingArea));
                break;
        }

        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            Dismissed?.Invoke(this, EventArgs.Empty);
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        // Sakriven prozor se uvek vraća u prozor (ceo ekran se ne pamti).
        if (!Visible)
        {
            ExitFullscreen();
        }

        base.OnVisibleChanged(e);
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
        SetCursorHidden(false);
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        var size = ClientSize;
        if (size.Width > 0 && size.Height > 0)
        {
            _buffers.MaximumBuffer = new Size(size.Width + 1, size.Height + 1);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var client = ClientRectangle;
        if (client.Width <= 0 || client.Height <= 0)
        {
            return;
        }

        using var buffer = _buffers.Allocate(e.Graphics, client);
        var graphics = buffer.Graphics;
        DrawVideo(graphics);
        DrawSubtitle(graphics);
        DrawOsd(graphics);
        if (_isFullscreen)
        {
            if (_isBarShown)
            {
                DrawControlBar(graphics);
            }
        }
        else
        {
            DrawChrome(graphics);
        }

        buffer.Render(e.Graphics);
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

        if (_isFullscreen)
        {
            OnBarMouseDown(e.Location);
            return;
        }

        var part = HitTest(e.Location);
        if (part is VideoWindowPart.CloseButton or VideoWindowPart.MinimizeButton or VideoWindowPart.FullscreenButton
            or VideoWindowPart.MenuButton)
        {
            _pressed = part;
            _isPressedOver = true;
            Capture = true;
            Invalidate();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);

        if (_isFullscreen)
        {
            OnBarMouseMove(e.Location);
            return;
        }

        var part = HitTest(e.Location);
        _toolTip.Update(_pressed == VideoWindowPart.None ? WindowToolTips.Get(part) : null, e.Location);
        if (_pressed != VideoWindowPart.None)
        {
            var isOver = part == _pressed;
            if (isOver != _isPressedOver)
            {
                _isPressedOver = isOver;
                Invalidate();
            }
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

        if (_isFullscreen)
        {
            OnBarMouseUp(e.Location);
            return;
        }

        var released = _pressed;
        var isOver = released != VideoWindowPart.None && HitTest(e.Location) == released;
        _pressed = VideoWindowPart.None;
        Capture = false;
        Invalidate();

        if (isOver)
        {
            Activate(released);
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

        var onPicture = _isFullscreen
            ? !_isBarShown || BarHitTest(e.Location) == VideoControlPart.None
            : HitTest(e.Location) == VideoWindowPart.Video;
        if (onPicture)
        {
            ToggleFullscreen();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _toolTip.Hide();
        _isBarHovered = false;
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);

        // Miš je otet (Alt+Tab, meni): pritisak i vučenje se prekidaju bez radnje.
        if (!Capture && (_pressed != VideoWindowPart.None || _barPressed != VideoControlPart.None || _barDragging != VideoControlPart.None))
        {
            _pressed = VideoWindowPart.None;
            _barPressed = VideoControlPart.None;
            _barDragging = VideoControlPart.None;
            Invalidate();
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseWheel(e);
        _executeShortcut(e.Delta > 0 ? ShortcutAction.VolumeUp : ShortcutAction.VolumeDown);
    }

    /// <summary>Prozori za koje se ovaj lepi (glavni, plejlista); daje ih vlasnik.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<IEnumerable<Rectangle>>? SnapTargets { get; set; }

    private static Point ToScreenPoint(IntPtr lParam)
    {
        var value = lParam.ToInt64();
        return new Point(unchecked((short)(value & LowWordMask)), unchecked((short)((value >> HighWordShift) & LowWordMask)));
    }

    private IEnumerable<Rectangle> GetSnapTargets() => SnapTargets?.Invoke() ?? [];

    /// <summary>
    /// Jedina veličina prozora (zahtev korisnika posle koraka 34, "kao na slici"): slika 480×270 na 96 DPI (16:9, uz DPI
    /// uvećanje) plus okvir; inače samo ceo ekran.
    /// </summary>
    public Size WindowSize => new(ScaleToDpi(DefaultVideoSize.Width), ScaleToDpi(DefaultVideoSize.Height) + ChromeHeight);

    private int ScaleToDpi(int value) => value * DeviceDpi / ReferenceDpi;

    // Veličina u pikselima skina, zaokružena naviše; donja traka se crta poravnata sa dnom prozora.
    private Size SkinSize => new(
        Math.Max(1, (ClientSize.Width + _zoom - 1) / _zoom),
        Math.Max(1, (ClientSize.Height + _zoom - 1) / _zoom));

    private VideoWindowAreas Areas => VideoWindowLayout.Compute(SkinSize);

    private int BottomBarTop => ClientSize.Height - (VideoWindowLayout.BottomBarHeight * _zoom);

    private int BottomOffset => ClientSize.Height - (SkinSize.Height * _zoom);

    /// <summary>Prostor slike u pikselima prozora.</summary>
    private Rectangle VideoArea => _isFullscreen
        ? ClientRectangle
        : Rectangle.FromLTRB(0, VideoWindowLayout.TitleBarHeight * _zoom, ClientSize.Width, Math.Max(VideoWindowLayout.TitleBarHeight * _zoom, BottomBarTop));

    private Rectangle BarBounds
    {
        get
        {
            var height = VideoControlBarLayout.Height * BarZoom;
            return new Rectangle(0, ClientSize.Height - height, ClientSize.Width, height);
        }
    }

    private Point ToSkinPoint(Point client) => client.Y >= BottomBarTop
        ? new Point(client.X / _zoom, (client.Y - BottomOffset) / _zoom)
        : new Point(client.X / _zoom, client.Y / _zoom);

    private VideoWindowPart HitTest(Point client) => VideoWindowLayout.HitTest(Areas, ToSkinPoint(client));

    // Veličina je stalna (nema vučenja ivica); naslovna traka pomera prozor.
    private int GetHitTestResult(Point client) =>
        HitTest(client) == VideoWindowPart.TitleBar ? HtCaption : HtClient;

    private void Activate(VideoWindowPart part)
    {
        switch (part)
        {
            case VideoWindowPart.CloseButton:
                Close();
                break;
            case VideoWindowPart.MinimizeButton:
                WindowState = FormWindowState.Minimized;
                break;
            case VideoWindowPart.FullscreenButton:
                ToggleFullscreen();
                break;
            case VideoWindowPart.MenuButton:
                var corner = Areas.MenuButton;
                MenuRequested?.Invoke(this, new VideoMenuEventArgs(PointToScreen(new Point(corner.Left * _zoom, BottomBarTop))));
                break;
        }
    }

    private void DrawVideo(Graphics graphics)
    {
        var area = VideoArea;
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        if (_frame is not { } frame)
        {
            using (var brush = new SolidBrush(TitleBackground))
            {
                graphics.FillRectangle(brush, area);
            }

            TextRenderer.DrawText(graphics, _trackName, _titleFont, area, TitleForeground, TitleFormat);
        }
        else
        {
            var target = VideoLayout.Fit(area, _aspectRatio);
            FillBars(graphics, area, target);
            var hdc = graphics.GetHdc();
            try
            {
                VideoFramePainter.Draw(hdc, frame, target);
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }
        }

        if (_overlay is { } old && _overlayOpacity > 0)
        {
            var target = VideoLayout.Fit(area, _overlayAspect);
            var hdc = graphics.GetHdc();
            try
            {
                _painter.DrawBlended(hdc, old, target, _overlayOpacity);
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }
        }
    }

    private static void FillBars(Graphics graphics, Rectangle area, Rectangle target)
    {
        using var brush = new SolidBrush(VideoBackground);
        if (target.Top > area.Top)
        {
            graphics.FillRectangle(brush, area.Left, area.Top, area.Width, target.Top - area.Top);
        }

        if (target.Bottom < area.Bottom)
        {
            graphics.FillRectangle(brush, area.Left, target.Bottom, area.Width, area.Bottom - target.Bottom);
        }

        if (target.Left > area.Left)
        {
            graphics.FillRectangle(brush, area.Left, target.Top, target.Left - area.Left, target.Height);
        }

        if (target.Right < area.Right)
        {
            graphics.FillRectangle(brush, target.Right, target.Top, area.Right - target.Right, target.Height);
        }
    }

    private static string? FindSubtitleFile(IDataObject? data) =>
        DroppedFiles.GetPaths(data).FirstOrDefault(path => SubtitleFile.IsSubtitleFile(path) && File.Exists(path));

    // Titl dole na slici, centriran, glatkim slovima sa crnim obrubom: iznad trake sa komandama kad se ona vidi i iznad
    // natpisa (naziv pesme) kad je on dole.
    private void DrawSubtitle(Graphics graphics)
    {
        if (_subtitle is not { Length: > 0 } text)
        {
            return;
        }

        var area = VideoArea;
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        var bottom = _isFullscreen && _isBarShown ? Math.Min(area.Bottom, BarBounds.Top) : area.Bottom;
        if (!_osdAtTop && _osd.GetText(_clock.Elapsed) is not null)
        {
            var osdPixels = GetOsdFontPixels(area);
            bottom -= (osdPixels * 2) + (osdPixels / OsdMarginDivisor);
        }

        var style = _subtitleStyle;
        var fontPixels = Math.Max(SubtitleMinFontPixels, area.Height * style.SizePercent / (PercentScale * SubtitleHeightDivisor));
        bottom = Math.Max(area.Top + (fontPixels * 2), bottom - ScaleToDpi(style.RaisePixels));
        var key = new SubtitleLayoutKey(text, area, bottom, fontPixels, style.FontFamily);
        if (_subtitlePath is null || key != _subtitleKey)
        {
            _subtitlePath?.Dispose();
            _subtitlePath = CreateSubtitlePath(key);
            _subtitleKey = key;
        }

        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var outline = GetSubtitleOutlineWidth(style.Outline, fontPixels);

        if (style.Background)
        {
            var bounds = _subtitlePath.GetBounds();
            bounds.Inflate((fontPixels / SubtitleBackgroundPaddingDivisor) + (outline / 2), (fontPixels / SubtitleBackgroundPaddingDivisor) + (outline / 2));
            using var background = new SolidBrush(Color.FromArgb(SubtitleBackgroundAlpha, Color.Black));
            graphics.FillRectangle(background, bounds);
        }

        if (style.Shadow)
        {
            var offset = Math.Max(SubtitleMinShadowOffset, fontPixels / SubtitleShadowDivisor);
            graphics.TranslateTransform(offset, offset);
            using (var shadow = new SolidBrush(Color.FromArgb(SubtitleShadowAlpha, Color.Black)))
            {
                graphics.FillPath(shadow, _subtitlePath);
            }

            if (outline > 0)
            {
                using var shadowPen = new Pen(Color.FromArgb(SubtitleShadowAlpha, Color.Black), outline) { LineJoin = LineJoin.Round };
                graphics.DrawPath(shadowPen, _subtitlePath);
            }

            graphics.TranslateTransform(-offset, -offset);
        }

        if (outline > 0)
        {
            using var pen = new Pen(Color.FromArgb(SubtitleOutlineAlpha, style.OutlineColor), outline) { LineJoin = LineJoin.Round };
            graphics.DrawPath(pen, _subtitlePath);
        }

        using (var brush = new SolidBrush(style.Color))
        {
            graphics.FillPath(brush, _subtitlePath);
        }

        graphics.Restore(state);
    }

    // Debljina obruba po podešavanju, srazmerna slovima (Normal je dosadašnji obrub).
    private static float GetSubtitleOutlineWidth(SubtitleOutline outline, int fontPixels) => outline switch
    {
        SubtitleOutline.None => 0f,
        SubtitleOutline.Thin => Math.Max(1f, fontPixels / SubtitleThinOutlineDivisor),
        SubtitleOutline.Thick => Math.Max(SubtitleMinThickOutline, fontPixels / SubtitleThickOutlineDivisor),
        _ => Math.Max(SubtitleMinOutline, fontPixels / SubtitleOutlineDivisor),
    };

    // Obris teksta, prelomljen u širinu slike i spušten tako da mu je dno na zadatoj visini.
    private static GraphicsPath CreateSubtitlePath(SubtitleLayoutKey key)
    {
        var path = new GraphicsPath();
        var margin = key.FontPixels / 2;
        var layout = new RectangleF(key.Area.Left + margin, 0, Math.Max(1, key.Area.Width - (2 * margin)), key.Area.Height * 2);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };

        FontFamily family;
        try
        {
            family = new FontFamily(key.FontFamily);
        }
        catch (ArgumentException)
        {
            // Font je uklonjen iz Windowsa dok program radi.
            family = new FontFamily(GenericFontFamilies.SansSerif);
        }

        using (family)
        {
            path.AddString(key.Text, family, (int)FontStyle.Regular, key.FontPixels, layout, format);
        }

        var bounds = path.GetBounds();
        using var move = new Matrix();
        move.Translate(0, key.Bottom - margin - bounds.Bottom);
        path.Transform(move);
        return path;
    }

    private static int GetOsdFontPixels(Rectangle area) => Math.Clamp(area.Height / OsdHeightDivisor, OsdMinFontPixels, OsdMaxFontPixels);

    // Natpis sa crnim obrubom, da se čita i na svetloj slici; dole iznad trake sa komandama kad se ona vidi.
    private void DrawOsd(Graphics graphics)
    {
        var text = _osd.GetText(_clock.Elapsed);
        _drawnOsd = text;
        if (text is null)
        {
            return;
        }

        var area = VideoArea;
        if (_isFullscreen && _isBarShown && !_osdAtTop)
        {
            area = Rectangle.FromLTRB(area.Left, area.Top, area.Right, BarBounds.Top);
        }

        var fontPixels = GetOsdFontPixels(area);
        if (_osdFont is null || fontPixels != _osdFontPixels)
        {
            _osdFont?.Dispose();
            _osdFont = new Font(FontFamily.GenericSansSerif, fontPixels, FontStyle.Bold, GraphicsUnit.Pixel);
            _osdFontPixels = fontPixels;
        }

        var margin = fontPixels / OsdMarginDivisor;
        var lineHeight = _osdFont.Height;
        var top = _osdAtTop ? area.Top + margin : area.Bottom - margin - lineHeight;
        var line = new Rectangle(area.Left + margin, top, Math.Max(0, area.Width - (2 * margin)), lineHeight);

        for (var dx = -OsdOutline; dx <= OsdOutline; dx += OsdOutline)
        {
            for (var dy = -OsdOutline; dy <= OsdOutline; dy += OsdOutline)
            {
                if (dx != 0 || dy != 0)
                {
                    var shadow = line;
                    shadow.Offset(dx, dy);
                    TextRenderer.DrawText(graphics, text, _osdFont, shadow, OsdOutlineColor, OsdFormat);
                }
            }
        }

        TextRenderer.DrawText(graphics, text, _osdFont, line, OsdText, OsdFormat);
    }

    private void DrawChrome(Graphics graphics)
    {
        var areas = Areas;
        var state = graphics.Save();
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;

        graphics.ScaleTransform(_zoom, _zoom);
        _skin.DrawWindowTitleBar(graphics, areas.TitleBar, Caption, _isActive);
        _skin.DrawButton(graphics, SkinButton.Minimize, areas.MinimizeButton, IsPressed(VideoWindowPart.MinimizeButton));
        _skin.DrawButton(graphics, SkinButton.Close, areas.CloseButton, IsPressed(VideoWindowPart.CloseButton));

        graphics.ResetTransform();
        graphics.TranslateTransform(0, BottomOffset);
        graphics.ScaleTransform(_zoom, _zoom);
        _skin.DrawWindowFrame(graphics, areas.BottomBar);
        _skin.DrawGlyphButton(graphics, areas.FullscreenButton, SkinGlyph.Fullscreen, IsPressed(VideoWindowPart.FullscreenButton));
        _skin.DrawGlyphButton(graphics, areas.MenuButton, SkinGlyph.Menu, IsPressed(VideoWindowPart.MenuButton));
        _skin.DrawListText(graphics, _info, areas.Info, _skin.List.Text, ListTextAlignment.Right);

        graphics.Restore(state);
    }

    private bool IsPressed(VideoWindowPart part) => _pressed == part && _isPressedOver;

    // ---- Ceo ekran: traka sa komandama ----

    private VideoControlBarAreas BarAreas => VideoControlBarLayout.Compute((ClientSize.Width + BarZoom - 1) / BarZoom);

    private Point ToBarPoint(Point client)
    {
        var bounds = BarBounds;
        return new Point(client.X / BarZoom, (client.Y - bounds.Top) / BarZoom);
    }

    private VideoControlPart BarHitTest(Point client) =>
        client.Y < BarBounds.Top ? VideoControlPart.None : VideoControlBarLayout.HitTest(BarAreas, ToBarPoint(client));

    private void DrawControlBar(Graphics graphics)
    {
        var areas = BarAreas;
        var bounds = BarBounds;
        var state = graphics.Save();
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        graphics.TranslateTransform(0, bounds.Top);
        graphics.ScaleTransform(BarZoom, BarZoom);

        var controls = _controls;
        _skin.DrawWindowFrame(graphics, areas.Bar);

        var position = _barDragging == VideoControlPart.PositionBar
            ? _dragFraction
            : controls.CanSeek ? SliderGeometry.PositionFraction(controls.Position, controls.Duration) : null;
        Rectangle? thumb = position is { } fraction ? SliderGeometry.GetThumb(areas.PositionBar, VideoControlBarLayout.PositionThumb, fraction) : null;
        _skin.DrawPositionBar(graphics, areas.PositionBar, thumb, _barDragging == VideoControlPart.PositionBar);

        var isPlaying = controls.Status is PlayerStatus.Playing or PlayerStatus.Loading;
        _skin.DrawButton(graphics, SkinButton.Previous, areas.Previous, IsBarPressed(VideoControlPart.Previous));
        _skin.DrawButton(graphics, isPlaying ? SkinButton.Pause : SkinButton.Play, areas.PlayPause, IsBarPressed(VideoControlPart.PlayPause));
        _skin.DrawButton(graphics, SkinButton.Stop, areas.Stop, IsBarPressed(VideoControlPart.Stop));
        _skin.DrawButton(graphics, SkinButton.Next, areas.Next, IsBarPressed(VideoControlPart.Next));

        var style = _skin.List;
        _skin.DrawListText(graphics, FormatTime(controls), areas.Time, style.Text, ListTextAlignment.Left);
        _skin.DrawListText(graphics, controls.Title, areas.Title, style.CurrentText, ListTextAlignment.Left);

        var volume = _barDragging == VideoControlPart.Volume ? _dragFraction : controls.Volume;
        var volumeThumb = SliderGeometry.GetThumb(areas.Volume, VideoControlBarLayout.VolumeThumb, volume);
        _skin.DrawSlider(graphics, SkinSlider.Volume, areas.Volume, volumeThumb, volume, _barDragging == VideoControlPart.Volume);
        _skin.DrawGlyphButton(graphics, areas.WindowButton, SkinGlyph.Windowed, IsBarPressed(VideoControlPart.WindowButton));

        graphics.Restore(state);
    }

    private static string FormatTime(VideoControlState controls)
    {
        if (controls.Status == PlayerStatus.Stopped)
        {
            return string.Empty;
        }

        var elapsed = LcdTime.FormatDuration(controls.Position);
        return controls.Duration is { } duration && duration > TimeSpan.Zero
            ? elapsed + TimeSeparator + LcdTime.FormatDuration(duration)
            : elapsed;
    }

    private bool IsBarPressed(VideoControlPart part) => _barPressed == part && _isBarPressedOver;

    private void OnBarMouseDown(Point client)
    {
        if (!_isBarShown)
        {
            return;
        }

        var part = BarHitTest(client);
        switch (part)
        {
            case VideoControlPart.PositionBar when _controls is { CanSeek: true, Duration: { } duration } && duration > TimeSpan.Zero:
            case VideoControlPart.Volume:
                _barDragging = part;
                Capture = true;
                UpdateBarDrag(client);
                break;
            case VideoControlPart.Previous:
            case VideoControlPart.PlayPause:
            case VideoControlPart.Stop:
            case VideoControlPart.Next:
            case VideoControlPart.WindowButton:
                _barPressed = part;
                _isBarPressedOver = true;
                Capture = true;
                break;
        }

        Invalidate(BarBounds);
    }

    private void OnBarMouseMove(Point client)
    {
        if (client != _lastMouse)
        {
            _lastMouse = client;
            _barVisibility.NoteMouseMoved(_clock.Elapsed);
        }

        _isBarHovered = _showControls && BarHitTest(client) != VideoControlPart.None;
        if (_barDragging != VideoControlPart.None)
        {
            UpdateBarDrag(client);
            Invalidate(BarBounds);
        }
        else if (_barPressed != VideoControlPart.None)
        {
            var isOver = BarHitTest(client) == _barPressed;
            if (isOver != _isBarPressedOver)
            {
                _isBarPressedOver = isOver;
                Invalidate(BarBounds);
            }
        }

        UpdateBarVisibility();
    }

    private void OnBarMouseUp(Point client)
    {
        if (_barDragging == VideoControlPart.PositionBar)
        {
            SeekRequested?.Invoke(this, new VideoValueEventArgs(_dragFraction));
        }

        var released = _barPressed;
        var isOver = released != VideoControlPart.None && BarHitTest(client) == released;
        _barDragging = VideoControlPart.None;
        _barPressed = VideoControlPart.None;
        Capture = false;
        Invalidate(BarBounds);

        if (!isOver)
        {
            return;
        }

        switch (released)
        {
            case VideoControlPart.Previous:
                _executeShortcut(ShortcutAction.Previous);
                break;
            case VideoControlPart.PlayPause:
                _executeShortcut(_controls.Status is PlayerStatus.Playing or PlayerStatus.Loading ? ShortcutAction.Pause : ShortcutAction.Play);
                break;
            case VideoControlPart.Stop:
                _executeShortcut(ShortcutAction.Stop);
                break;
            case VideoControlPart.Next:
                _executeShortcut(ShortcutAction.Next);
                break;
            case VideoControlPart.WindowButton:
                ExitFullscreen();
                break;
        }
    }

    // Traka pozicije samo pomera klizač, a premotava kad se pusti; glasnoća važi odmah.
    private void UpdateBarDrag(Point client)
    {
        var areas = BarAreas;
        var x = ToBarPoint(client).X;
        switch (_barDragging)
        {
            case VideoControlPart.PositionBar:
                _dragFraction = SliderGeometry.GetFraction(areas.PositionBar, VideoControlBarLayout.PositionThumb, x);
                break;
            case VideoControlPart.Volume:
                _dragFraction = SliderGeometry.GetFraction(areas.Volume, VideoControlBarLayout.VolumeThumb, x);
                VolumeRequested?.Invoke(this, new VideoValueEventArgs(_dragFraction));
                break;
        }
    }

    private void OnUiTick()
    {
        UpdateBarVisibility();

        // Natpis je istekao: slika se crta ponovo bez njega (i kad slika stoji, npr. u pauzi).
        if (!string.Equals(_osd.GetText(_clock.Elapsed), _drawnOsd, StringComparison.Ordinal))
        {
            Invalidate();
        }

        UpdateUiTimer();
    }

    private void UpdateBarVisibility()
    {
        var isHeld = _isBarHovered || _barDragging != VideoControlPart.None || _barPressed != VideoControlPart.None;
        var isActive = _isFullscreen && _barVisibility.IsShown(_clock.Elapsed, isHeld);
        // Kursor se krije samo dok je prozor aktivan: dijalog otvoren preko celog ekrana (npr. Ctrl+S) mora da ga ima.
        SetCursorHidden(_isFullscreen && !isActive && _isActive);

        var isShown = isActive && _showControls;
        if (isShown != _isBarShown)
        {
            _isBarShown = isShown;
            if (!isShown)
            {
                _isBarHovered = false;
            }

            Invalidate();
        }
    }

    private void SetCursorHidden(bool hidden)
    {
        if (hidden == _isCursorHidden)
        {
            return;
        }

        _isCursorHidden = hidden;
        if (hidden)
        {
            Cursor.Hide();
        }
        else
        {
            Cursor.Show();
        }
    }

    // Tajmer radi samo dok ima šta da se sakrije (traka, kursor, natpis).
    private void UpdateUiTimer()
    {
        var isNeeded = _isFullscreen || _osd.GetText(_clock.Elapsed) is not null || _drawnOsd is not null;
        if (isNeeded && !_uiTimer.Enabled)
        {
            _uiTimer.Start();
        }
        else if (!isNeeded && _uiTimer.Enabled)
        {
            _uiTimer.Stop();
        }
    }
}
