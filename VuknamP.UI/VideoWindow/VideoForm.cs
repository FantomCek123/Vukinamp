using System.Runtime.InteropServices;
using VuknamP.UI.Shortcuts;
using VuknamP.Video.Frames;

namespace VuknamP.UI.VideoWindow;

/// <summary>
/// Prozor "Video": slika pesme koja svira, u svom odnosu stranica, sa crnim trakama gde ne popunjava prozor. Za pesmu
/// bez slike tamna pozadina sa nazivom pesme. Zatvaranje ga samo sakriva (<see cref="Dismissed"/>).
/// </summary>
/// <remarks>
/// Slika se crta preko GDI-ja (<c>StretchDIBits</c>) pravo iz niza piksela dekodera, bez Bitmap-a po slici; prozor se
/// ponovo crta samo kad stigne nova slika ili se promeni veličina. Prečice idu glavnom prozoru, kao iz plejliste.
/// Ostatak prozora (lepljenje, Normal/Half/Double size, ceo ekran, meni, natpis na slici) je korak 34.
/// </remarks>
public sealed class VideoForm : Form
{
    private const string WindowTitle = "Video";
    private const int ReferenceDpi = 96;
    private const float TitleFontSize = 11f;

    private static readonly Size DefaultClientSize = new(480, 270);
    private static readonly Size MinimumClientSize = new(160, 90);
    private static readonly Color VideoBackground = Color.Black;
    private static readonly Color TitleBackground = Color.FromArgb(16, 16, 24);
    private static readonly Color TitleForeground = Color.FromArgb(0, 226, 0);

    private const TextFormatFlags TitleFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
        | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

    private readonly Func<ShortcutAction, bool> _executeShortcut;
    private readonly Font _titleFont;
    private VideoFrame? _frame;
    private double _aspectRatio;
    private string _trackName = string.Empty;
    private bool _isPlaced;

    /// <param name="executeShortcut">Izvršava prečicu (glavni prozor); vraća da li je izvršena.</param>
    public VideoForm(Func<ShortcutAction, bool> executeShortcut)
    {
        ArgumentNullException.ThrowIfNull(executeShortcut);
        _executeShortcut = executeShortcut;

        Text = WindowTitle;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.Manual;
        BackColor = VideoBackground;
        ClientSize = ScaleSize(DefaultClientSize);
        MinimumSize = SizeFromClientSize(ScaleSize(MinimumClientSize));
        _titleFont = new Font(FontFamily.GenericSansSerif, TitleFontSize);

        // Sve crta OnPaint (slika i crne trake), bez brisanja pozadine, pa ne treperi.
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = false;
    }

    /// <summary>Korisnik je zatvorio prozor (krstić, Alt+F4); prozor je sakriven.</summary>
    public event EventHandler? Dismissed;

    /// <summary>Slika koja se prikazuje; null je naziv pesme na tamnoj pozadini.</summary>
    public VideoFrame? Frame => _frame;

    /// <summary>Naziv pesme za prikaz bez slike.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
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
            if (_frame is null)
            {
                Invalidate();
            }
        }
    }

    /// <summary>
    /// Nova slika (ili null: naziv pesme). Ista slika se ne crta ponovo.
    /// </summary>
    /// <param name="frame">Slika iz dekodera; važi do sledećeg poziva.</param>
    /// <param name="aspectRatio">Odnos stranica za prikaz (širina / visina); nula ili manje znači po veličini slike.</param>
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        _executeShortcut(ShortcutCatalog.Find(keyData, ShortcutScope.VideoWindow)) || base.ProcessCmdKey(ref msg, keyData);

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

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var client = ClientRectangle;
        if (client.Width <= 0 || client.Height <= 0)
        {
            return;
        }

        if (_frame is not { } frame)
        {
            e.Graphics.Clear(TitleBackground);
            TextRenderer.DrawText(e.Graphics, _trackName, _titleFont, client, TitleForeground, TitleFormat);
            return;
        }

        var aspectRatio = _aspectRatio > 0 ? _aspectRatio : (double)frame.Width / frame.Height;
        var target = VideoLayout.Fit(client, aspectRatio);
        FillBars(e.Graphics, client, target);
        DrawFrame(e.Graphics, frame, target);
    }

    private static void FillBars(Graphics graphics, Rectangle client, Rectangle target)
    {
        using var brush = new SolidBrush(VideoBackground);
        if (target.Top > client.Top)
        {
            graphics.FillRectangle(brush, client.Left, client.Top, client.Width, target.Top - client.Top);
        }

        if (target.Bottom < client.Bottom)
        {
            graphics.FillRectangle(brush, client.Left, target.Bottom, client.Width, client.Bottom - target.Bottom);
        }

        if (target.Left > client.Left)
        {
            graphics.FillRectangle(brush, client.Left, target.Top, target.Left - client.Left, target.Height);
        }

        if (target.Right < client.Right)
        {
            graphics.FillRectangle(brush, target.Right, target.Top, client.Right - target.Right, target.Height);
        }
    }

    private static unsafe void DrawFrame(Graphics graphics, VideoFrame frame, Rectangle target)
    {
        var header = new VideoWindowNativeMethods.BitmapInfoHeader
        {
            Size = (uint)Marshal.SizeOf<VideoWindowNativeMethods.BitmapInfoHeader>(),
            Width = frame.Width,
            Height = -frame.Height,
            Planes = 1,
            BitCount = VideoWindowNativeMethods.BitsPerPixel,
            Compression = VideoWindowNativeMethods.BiRgb,
        };

        var hdc = graphics.GetHdc();
        try
        {
            _ = VideoWindowNativeMethods.SetStretchBltMode(hdc, VideoWindowNativeMethods.StretchHalftone);
            _ = VideoWindowNativeMethods.SetBrushOrgEx(hdc, 0, 0, 0);
            fixed (byte* bits = frame.Pixels)
            {
                _ = VideoWindowNativeMethods.StretchDIBits(
                    hdc,
                    target.X,
                    target.Y,
                    target.Width,
                    target.Height,
                    0,
                    0,
                    frame.Width,
                    frame.Height,
                    bits,
                    in header,
                    VideoWindowNativeMethods.DibRgbColors,
                    VideoWindowNativeMethods.SourceCopy);
            }
        }
        finally
        {
            graphics.ReleaseHdc(hdc);
        }
    }

    private Size ScaleSize(Size size) =>
        new(size.Width * DeviceDpi / ReferenceDpi, size.Height * DeviceDpi / ReferenceDpi);
}
