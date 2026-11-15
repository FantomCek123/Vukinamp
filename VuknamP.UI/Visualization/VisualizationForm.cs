using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using VuknamP.Core.Settings;
using VuknamP.Playback.Player;
using VuknamP.UI.Settings;
using VuknamP.UI.Shell;
using VuknamP.UI.Shortcuts;

namespace VuknamP.UI.Visualization;

/// <summary>
/// Prozor "Visualization" (Winamp: Visualization > Start/Stop plug-in, Ctrl+Shift+K): vizualizatori od zvuka
/// (<see cref="VisualizerPresets"/>) preko celog prozora, koji se sami smenjuju uz pretapanje
/// (<see cref="VisualizerCycle"/>) na svakih 10–15 s, uz meko pretapanje; korisnik ih ne bira. Dvoklik, Alt+Enter ili
/// desni klik prebacuju na ceo ekran, Esc vraća. Krstić ga samo sakriva.
/// </summary>
/// <remarks>
/// Slika se računa u manjoj veličini (najviše <see cref="GetMaxInternalWidth"/> piksela širine, po podešavanju
/// kvaliteta) i glatko rasteže na prozor; tajmer radi 30 puta u sekundi i samo dok je prozor vidljiv. Ostali tasteri
/// idu glavnom prozoru (Play, Next, glasnoća...).
/// </remarks>
public sealed class VisualizationForm : Form
{
    public const string Title = "Visualization";

    /// <summary>Broj opsega spektra za zrake i stubiće.</summary>
    public const int SpectrumBands = 48;

    private const int FrameIntervalMilliseconds = 33;
    private const int BassBands = 5;
    private const int MinInternalSize = 2;

    private static readonly Size DefaultClientSize = new(640, 360);
    private static readonly Size MinimumClientSize = new(240, 135);

    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly Func<ShortcutAction, bool> _executeShortcut;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _fullscreenItem;
    private readonly ImageAttributes _edgeAttributes = new();
    private readonly float[] _bands = new float[SpectrumBands];
    private readonly Random _random = new();

    private VisualizerCycle? _cycle;
    private Bitmap? _bitmap;
    private int[] _pixels = [];
    private float[] _waveform = [];
    private TimeSpan _lastFrame;
    private Rectangle _windowedBounds;
    private bool _isFullscreen;
    private bool _hasBeenShown;

    /// <param name="player">Izvor talasnog oblika i spektra.</param>
    /// <param name="settings">Kvalitet slike (strana "Visualization").</param>
    /// <param name="executeShortcut">Prečice koje prozor ne obrađuje sam idu glavnom prozoru.</param>
    public VisualizationForm(IPlayer player, ISettings settings, Func<ShortcutAction, bool> executeShortcut)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(executeShortcut);

        _player = player;
        _settings = settings;
        _executeShortcut = executeShortcut;

        Text = Title;
        Icon = AppIcon.Load();
        BackColor = Color.Black;
        ClientSize = DefaultClientSize;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = true;
        KeyPreview = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        MinimumSize = SizeFromClientSize(MinimumClientSize);

        // Bilinearno rastezanje bez tamnog ruba na ivicama slike.
        _edgeAttributes.SetWrapMode(WrapMode.TileFlipXY);

        // Vizualizatori se menjaju sami; meni ima samo ceo ekran i zatvaranje.
        _fullscreenItem = new ToolStripMenuItem("Full screen\tAlt+Enter / double-click");
        _fullscreenItem.Click += (_, _) => ToggleFullscreen();
        var close = new ToolStripMenuItem("Close\t" + ShortcutCatalog.GetKeyText(ShortcutAction.ToggleVisualizationWindow));
        close.Click += (_, _) => Hide();
        _menu = new ContextMenuStrip();
        _menu.Items.AddRange([_fullscreenItem, close]);
        _menu.Opening += (_, _) => _fullscreenItem.Checked = _isFullscreen;
        MenuShortcutText.Apply(_menu.Items);
        ContextMenuStrip = _menu;

        _timer = new System.Windows.Forms.Timer { Interval = FrameIntervalMilliseconds };
        _timer.Tick += (_, _) => RenderFrame();
        _settings.Changed += OnSettingsChanged;
    }

    /// <summary>Prozor je na celom ekranu.</summary>
    public bool IsFullscreen => _isFullscreen;

    /// <summary>Vizualizator koji se prikazuje; null pre prve sličice.</summary>
    public VisualizerDefinition? CurrentVisualizer => _cycle?.Current;

    /// <summary>Položaj i veličina za sesiju: u prozoru (ne na celom ekranu); null dok prozor nije otvaran ni vraćen.</summary>
    public Rectangle? SavedBounds => _hasBeenShown ? (_isFullscreen ? _windowedBounds : Bounds) : null;

    /// <summary>Veličina unutrašnje slike (pre rastezanja); prazna dok prozor nema veličinu.</summary>
    public Size InternalSize => _cycle is null ? Size.Empty : new Size(_cycle.Width, _cycle.Height);

    /// <summary>Najveća širina unutrašnje slike za izabrani kvalitet.</summary>
    public static int GetMaxInternalWidth(VisualizationQuality quality) => quality switch
    {
        VisualizationQuality.Low => 320,
        VisualizationQuality.High => 640,
        _ => 480,
    };

    /// <summary>Položaj i veličina iz sesije (pre prvog prikaza).</summary>
    public void RestoreLayout(Point location, Size? size)
    {
        if (size is { } restored)
        {
            Size = restored;
        }

        Location = location;
        _hasBeenShown = true;
    }

    /// <summary>Otvara prozor; prvi put desno od glavnog prozora.</summary>
    public void Open(Form owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (!_hasBeenShown)
        {
            var area = Screen.FromControl(owner).WorkingArea;
            Location = new Point(
                Math.Clamp(owner.Right, area.Left, Math.Max(area.Left, area.Right - Width)),
                Math.Clamp(owner.Top, area.Top, Math.Max(area.Top, area.Bottom - Height)));
            _hasBeenShown = true;
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        Show(owner);
        Activate();
    }

    public void ToggleFullscreen()
    {
        if (_isFullscreen)
        {
            ExitFullscreen();
            return;
        }

        _windowedBounds = Bounds;
        _isFullscreen = true;
        FormBorderStyle = FormBorderStyle.None;
        Bounds = Screen.FromControl(this).Bounds;
    }

    public void ExitFullscreen()
    {
        if (!_isFullscreen)
        {
            return;
        }

        _isFullscreen = false;
        FormBorderStyle = FormBorderStyle.Sizable;
        Bounds = _windowedBounds;
    }

    /// <summary>Jedna sličica odmah (inače je zove tajmer); dok je prozor skriven ili minimizovan ne radi ništa.</summary>
    public void RenderFrame()
    {
        if (!Visible || WindowState == FormWindowState.Minimized)
        {
            return;
        }

        EnsureBuffers();
        if (_cycle is null || _bitmap is null)
        {
            return;
        }

        var now = _clock.Elapsed;
        var elapsed = now - _lastFrame;
        _lastFrame = now;

        var hasSound = _player.ReadWaveform(_waveform);
        _player.ReadSpectrum(_bands);
        var bass = 0f;
        for (var i = 0; i < BassBands; i++)
        {
            bass += _bands[i];
        }

        _cycle.Step(hasSound ? _waveform : [], _bands, bass / BassBands, elapsed);
        _cycle.Render(_pixels);

        var data = _bitmap.LockBits(new Rectangle(Point.Empty, _bitmap.Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        try
        {
            for (var y = 0; y < _bitmap.Height; y++)
            {
                Marshal.Copy(_pixels, y * _bitmap.Width, data.Scan0 + (y * data.Stride), _bitmap.Width);
            }
        }
        finally
        {
            _bitmap.UnlockBits(data);
        }

        Invalidate();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);

        if (Visible)
        {
            _lastFrame = _clock.Elapsed;
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        // Krstić i Alt+F4 samo sakrivaju prozor; program ga zatvara pri izlazu.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            ExitFullscreen();
            Hide();
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        EnsureBuffers();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDoubleClick(e);

        if (e.Button == MouseButtons.Left)
        {
            ToggleFullscreen();
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var action = ShortcutCatalog.Find(keyData, ShortcutScope.VisualizationWindow);
        if (action == ShortcutAction.None)
        {
            action = ShortcutCatalog.Find(keyData, ShortcutScope.MainWindow);
        }

        switch (action)
        {
            case ShortcutAction.ExitFullscreen when _isFullscreen:
                ExitFullscreen();
                return true;
            case ShortcutAction.ToggleFullscreen:
                ToggleFullscreen();
                return true;
            case ShortcutAction.None:
            case ShortcutAction.ExitFullscreen:
                break;
            default:
                if (_executeShortcut(action))
                {
                    return true;
                }

                break;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Ceo prozor crta OnPaint.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        if (_bitmap is null)
        {
            graphics.Clear(Color.Black);
            return;
        }

        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.InterpolationMode = InterpolationMode.Bilinear;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.DrawImage(_bitmap, ClientRectangle, 0, 0, _bitmap.Width, _bitmap.Height, GraphicsUnit.Pixel, _edgeAttributes);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _settings.Changed -= OnSettingsChanged;
            _timer.Dispose();
            _menu.Dispose();
            _edgeAttributes.Dispose();
            _bitmap?.Dispose();
            Icon?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (!e.Affects(VisualizationQualitySetting.Instance) || IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(() => EnsureBuffers(force: true));
        }
        else
        {
            EnsureBuffers(force: true);
        }
    }

    // Unutrašnja slika prati odnos stranica prozora, ali nije šira od granice kvaliteta.
    private void EnsureBuffers(bool force = false)
    {
        var client = ClientSize;
        if (client.Width <= 0 || client.Height <= 0 || IsDisposed)
        {
            return;
        }

        var maxWidth = GetMaxInternalWidth(_settings.GetValue(VisualizationQualitySetting.Instance));
        var scale = Math.Max(1, (int)Math.Ceiling((double)client.Width / maxWidth));
        var width = Math.Max(MinInternalSize, client.Width / scale);
        var height = Math.Max(MinInternalSize, client.Height / scale);

        if (!force && _cycle is not null && _cycle.Width == width && _cycle.Height == height)
        {
            return;
        }

        if (_cycle is null)
        {
            _cycle = new VisualizerCycle(VisualizerPresets.All, width, height, _random);
        }
        else
        {
            _cycle.Resize(width, height);
        }

        _bitmap?.Dispose();
        _bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb);
        _pixels = new int[width * height];
        _waveform = new float[width];
    }
}
