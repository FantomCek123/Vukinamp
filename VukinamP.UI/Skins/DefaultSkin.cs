using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using VukinamP.Playback.Player;
using VukinamP.UI.Visualization;

namespace VukinamP.UI.Skins;

/// <summary>
/// Ugrađeni tamni skin u duhu klasičnog Winampa, nacrtan vektorski (bez slika): oštar je pri svakom uvećanju i
/// podržava sva slova u nazivu pesme (ćčšđž). LCD cifre su segmentne, sa slabo vidljivim neupaljenim segmentima.
/// </summary>
public sealed class DefaultSkin : ISkin
{
    public const string SkinName = "VukinamP";

    public const string DefaultFontFamily = "Segoe UI";
    private const float TitleFontSize = 8.5f;
    private const float CaptionFontSize = 7f;
    private const float LabelFontSize = 5.5f;
    private const string Caption = "VUKINAMP";
    private const string ShuffleLabel = "SHUFFLE";
    private const string RepeatLabel = "REP";
    private const string PlaylistLabel = "PL";
    private const float ListFontSize = 8f;
    private const int TextInset = 2;
    private const int ScrollThumbGripInset = 2;

    // Razmak između težina i sata na displeju tranzicije.
    private const int TransitionGap = 4;

    // "Svetli u mraku" (zahtev korisnika, kao Winamp): svetla slova na crnom dobijaju blagu auru iste boje (osam kopija
    // pomerenih za GlowOffset, providnost GlowAlpha) i malo deblje linije (druga kopija pomerena za StrokeOffset).
    private const int GlowAlpha = 55;
    private const float GlowOffset = 0.75f;
    private const float StrokeOffset = 0.35f;

    private static readonly (float X, float Y)[] GlowDirections =
    [
        (-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, 1), (-1, 1), (1, -1),
    ];

    // Najšira mera za tekst koji se ne prelama (natpis može biti duži od prostora).
    private const float UnboundedTextWidth = 10_000f;

    // Segmenti cifre u ćeliji 8×13: a (gore), b (gore desno), c (dole desno), d (dole), e (dole levo), f (gore levo), g (sredina).
    private const int SegmentA = 1;
    private const int SegmentB = 2;
    private const int SegmentC = 4;
    private const int SegmentD = 8;
    private const int SegmentE = 16;
    private const int SegmentF = 32;
    private const int SegmentG = 64;
    private const int AllSegments = 127;

    private static readonly Rectangle[] Segments =
    [
        new(2, 0, 4, 2),
        new(6, 1, 2, 5),
        new(6, 6, 2, 6),
        new(2, 11, 4, 2),
        new(0, 6, 2, 6),
        new(0, 1, 2, 5),
        new(2, 5, 4, 2),
    ];

    private static readonly int[] DigitSegments =
    [
        SegmentA | SegmentB | SegmentC | SegmentD | SegmentE | SegmentF,
        SegmentB | SegmentC,
        SegmentA | SegmentB | SegmentD | SegmentE | SegmentG,
        SegmentA | SegmentB | SegmentC | SegmentD | SegmentG,
        SegmentB | SegmentC | SegmentF | SegmentG,
        SegmentA | SegmentC | SegmentD | SegmentF | SegmentG,
        SegmentA | SegmentC | SegmentD | SegmentE | SegmentF | SegmentG,
        SegmentA | SegmentB | SegmentC,
        AllSegments,
        SegmentA | SegmentB | SegmentC | SegmentD | SegmentF | SegmentG,
    ];

    // Paleta.
    private static readonly Color Window = Color.FromArgb(0x23, 0x24, 0x2E);
    private static readonly Color WindowLight = Color.FromArgb(0x44, 0x47, 0x58);
    private static readonly Color WindowDark = Color.FromArgb(0x0E, 0x0E, 0x14);
    private static readonly Color Lcd = Color.FromArgb(0x00, 0x00, 0x00);
    private static readonly Color LcdText = Color.FromArgb(0x00, 0xFF, 0x00);
    private static readonly Color LcdDim = Color.FromArgb(0x00, 0xA8, 0x00);
    private static readonly Color LcdGhost = Color.FromArgb(0x07, 0x17, 0x0D);
    private static readonly Color LcdPressed = Color.FromArgb(0x0A, 0x22, 0x14);
    private static readonly Color TitleActiveTop = Color.FromArgb(0x3A, 0x48, 0x82);
    private static readonly Color TitleActiveBottom = Color.FromArgb(0x1A, 0x20, 0x44);
    private static readonly Color TitleInactiveTop = Color.FromArgb(0x3C, 0x3D, 0x46);
    private static readonly Color TitleInactiveBottom = Color.FromArgb(0x24, 0x25, 0x2C);
    private static readonly Color CaptionText = Color.FromArgb(0xC8, 0xCE, 0xE4);
    private static readonly Color Face = Color.FromArgb(0x3A, 0x3D, 0x4C);
    private static readonly Color FacePressed = Color.FromArgb(0x26, 0x28, 0x32);
    private static readonly Color FaceLight = Color.FromArgb(0x62, 0x67, 0x7C);
    private static readonly Color FaceDark = Color.FromArgb(0x12, 0x13, 0x19);
    private static readonly Color Glyph = Color.FromArgb(0xD6, 0xDA, 0xE6);
    private static readonly Color GlyphPressed = Color.FromArgb(0x9A, 0xA0, 0xB4);
    private static readonly Color LedOn = Color.FromArgb(0x3C, 0xFF, 0x6A);
    private static readonly Color LedOff = Color.FromArgb(0x1C, 0x3A, 0x24);
    private static readonly Color Groove = Color.FromArgb(0x0A, 0x0A, 0x0F);
    private static readonly Color VolumeLow = Color.FromArgb(0x2F, 0xC0, 0x4F);
    private static readonly Color VolumeHigh = Color.FromArgb(0xD8, 0xB0, 0x2A);
    private static readonly Color BalanceFill = Color.FromArgb(0x3A, 0x8F, 0xD9);
    private static readonly Color PositionFill = Color.FromArgb(0x2C, 0x55, 0x8A);
    private static readonly Color Thumb = Color.FromArgb(0xA8, 0xB0, 0xC4);
    private static readonly Color ThumbPressed = Color.FromArgb(0xDC, 0xE2, 0xF0);
    private static readonly Color ListBackground = Color.FromArgb(0x00, 0x00, 0x00);
    private static readonly Color ListText = Color.FromArgb(0x00, 0xFF, 0x00);
    private static readonly Color ListCurrentText = Color.FromArgb(0xFF, 0xFF, 0xFF);
    private static readonly Color ListSelected = Color.FromArgb(0x1E, 0x3A, 0x78);
    private static readonly Color ListHint = Color.FromArgb(0x3C, 0x8C, 0x3C);
    private static readonly Color ListDropMarker = Color.FromArgb(0xFF, 0xC8, 0x3C);
    private static readonly Color TabInactive = Color.FromArgb(0x2C, 0x2E, 0x3A);
    private static readonly Color TabInactiveText = Color.FromArgb(0xA4, 0xAA, 0xBE);

    // Stubići i osciloskop u klasičnim Winamp bojama, na pozadini LCD-a ovog skina; vrhovi su beli (zahtev korisnika),
    // da se jasno vidi kako padaju.
    private static readonly VisualizationPalette VisualizationColors = VisualizationPalette.Classic with
    {
        Background = Lcd,
        Dots = LcdGhost,
        Peak = Color.FromArgb(0xFF, 0xFF, 0xFF),
    };

    private readonly StringFormat _listLeftFormat;
    private readonly StringFormat _listCenterFormat;
    private readonly StringFormat _listRightFormat;
    private readonly StringFormat _lineFormat;
    private readonly StringFormat _centeredFormat;

    // Font teksta je podešavanje ("Window font"), pa se fontovi prave ponovo kad se promeni.
    private string _fontFamily;
    private Font _titleFont;
    private Font _captionFont;
    private Font _labelFont;
    private Font _listFont;
    private Bitmap? _visualizationBitmap;
    private int[] _visualizationPixels = [];

    /// <param name="fontFamily">Font teksta; nepoznat (nije instaliran) zamenjuje Windows sličnim.</param>
    public DefaultSkin(string fontFamily = DefaultFontFamily)
    {
        ArgumentNullException.ThrowIfNull(fontFamily);

        _fontFamily = fontFamily;
        (_titleFont, _captionFont, _labelFont, _listFont) = CreateFonts(fontFamily);

        _lineFormat = new StringFormat(StringFormat.GenericTypographic)
        {
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.None,
        };
        _lineFormat.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;

        _centeredFormat = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.None,
        };
        _centeredFormat.FormatFlags |= StringFormatFlags.NoWrap;

        _listLeftFormat = CreateListFormat(StringAlignment.Near);
        _listCenterFormat = CreateListFormat(StringAlignment.Center);
        _listRightFormat = CreateListFormat(StringAlignment.Far);
    }

    public event EventHandler? FontChanged;

    public string Name => SkinName;

    public string FontFamily => _fontFamily;

    public void SetFontFamily(string family)
    {
        ArgumentNullException.ThrowIfNull(family);

        if (string.Equals(family, _fontFamily, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var old = (_titleFont, _captionFont, _labelFont, _listFont);
        _fontFamily = family;
        (_titleFont, _captionFont, _labelFont, _listFont) = CreateFonts(family);
        old._titleFont.Dispose();
        old._captionFont.Dispose();
        old._labelFont.Dispose();
        old._listFont.Dispose();
        FontChanged?.Invoke(this, EventArgs.Empty);
    }

    public ListStyle List { get; } = new()
    {
        Background = ListBackground,
        Text = ListText,
        CurrentText = ListCurrentText,
        SelectedBackground = ListSelected,
        Caret = ListText,
        DropMarker = ListDropMarker,
        Hint = ListHint,
    };

    public void DrawBackground(Graphics graphics, Rectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        Fill(graphics, Window, bounds);
        Bevel(graphics, bounds, WindowLight, WindowDark);

        DrawPanel(graphics, MainWindow.MainWindowLayout.Display);
        DrawPanel(graphics, MainWindow.MainWindowLayout.TitleDisplay);
    }

    public void DrawTitleBar(Graphics graphics, Rectangle bounds, bool isActive)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        using (var brush = new LinearGradientBrush(
                   bounds,
                   isActive ? TitleActiveTop : TitleInactiveTop,
                   isActive ? TitleActiveBottom : TitleInactiveBottom,
                   LinearGradientMode.Vertical))
        {
            graphics.FillRectangle(brush, bounds);
        }

        Bevel(graphics, bounds, WindowLight, WindowDark);
        DrawCenteredText(graphics, Caption, _captionFont, isActive ? CaptionText : GlyphPressed, bounds);
    }

    public void DrawButton(Graphics graphics, SkinButton button, Rectangle bounds, bool isPressed)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        Fill(graphics, isPressed ? FacePressed : Face, bounds);
        Bevel(graphics, bounds, isPressed ? FaceDark : FaceLight, isPressed ? FaceLight : FaceDark);

        // Pritisnuto dugme "propada": znak se pomera za piksel.
        var shift = isPressed ? 1 : 0;
        var center = new PointF(bounds.X + (bounds.Width / 2f) + shift, bounds.Y + (bounds.Height / 2f) + shift);
        var color = isPressed ? GlyphPressed : Glyph;

        switch (button)
        {
            case SkinButton.Menu:
                Polygon(graphics, color, center, (-2.5f, -1f), (2.5f, -1f), (0f, 2f));
                break;
            case SkinButton.Minimize:
                Fill(graphics, color, new RectangleF(center.X - 2.5f, center.Y + 1.5f, 5, 1));
                break;
            case SkinButton.Close:
                Cross(graphics, color, center);
                break;
            case SkinButton.Previous:
                Fill(graphics, color, new RectangleF(center.X - 5, center.Y - 4, 2, 8));
                Polygon(graphics, color, center, (4f, -4f), (4f, 4f), (-3f, 0f));
                break;
            case SkinButton.Play:
                Polygon(graphics, color, center, (-3f, -4.5f), (-3f, 4.5f), (4.5f, 0f));
                break;
            case SkinButton.Pause:
                Fill(graphics, color, new RectangleF(center.X - 4, center.Y - 4, 3, 8));
                Fill(graphics, color, new RectangleF(center.X + 1, center.Y - 4, 3, 8));
                break;
            case SkinButton.Stop:
                Fill(graphics, color, new RectangleF(center.X - 4, center.Y - 4, 8, 8));
                break;
            case SkinButton.Next:
                Polygon(graphics, color, center, (-4f, -4f), (-4f, 4f), (3f, 0f));
                Fill(graphics, color, new RectangleF(center.X + 3, center.Y - 4, 2, 8));
                break;
            case SkinButton.Eject:
                Polygon(graphics, color, center, (-5f, 1f), (5f, 1f), (0f, -4f));
                Fill(graphics, color, new RectangleF(center.X - 5, center.Y + 2.5f, 10, 2));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(button), button, "Nepoznato dugme.");
        }
    }

    public void DrawToggle(Graphics graphics, SkinToggle toggle, Rectangle bounds, bool isOn, bool isPressed)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        Fill(graphics, isPressed ? FacePressed : Face, bounds);
        Bevel(graphics, bounds, isPressed ? FaceDark : FaceLight, isPressed ? FaceLight : FaceDark);

        var led = new Rectangle(bounds.X + 3, bounds.Y + ((bounds.Height - 4) / 2), 4, 4);
        Fill(graphics, isOn ? LedOn : LedOff, led);

        var textArea = Rectangle.FromLTRB(led.Right + 1, bounds.Top, bounds.Right - 1, bounds.Bottom);
        var color = isPressed ? GlyphPressed : Glyph;

        var label = toggle switch
        {
            SkinToggle.Shuffle => ShuffleLabel,
            SkinToggle.Repeat => RepeatLabel,
            SkinToggle.Playlist => PlaylistLabel,
            _ => throw new ArgumentOutOfRangeException(nameof(toggle), toggle, "Nepoznato dugme."),
        };

        DrawCenteredText(graphics, label, _labelFont, color, textArea);
    }

    // Samo lampica i znak zvučnika na pozadini, bez lica dugmeta: pokazuje stanje, ne klikće se. Lampica svetli dok
    // se zvuk čuje, a gasi se kad je Mute uključen (odluka korisnika).
    public void DrawMuteIndicator(Graphics graphics, Rectangle bounds, bool isMuted)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        var led = new Rectangle(bounds.X + 3, bounds.Y + ((bounds.Height - 4) / 2), 4, 4);
        Fill(graphics, isMuted ? LedOff : LedOn, led);
        DrawSpeaker(graphics, Glyph, Rectangle.FromLTRB(led.Right + 1, bounds.Top, bounds.Right - 1, bounds.Bottom), shift: 0);
    }

    // Zvučnik sa jednim talasom, centriran u oblasti.
    private static void DrawSpeaker(Graphics graphics, Color color, Rectangle area, int shift)
    {
        var center = new PointF(area.X + (area.Width / 2f) + shift, area.Y + (area.Height / 2f) + shift);
        Fill(graphics, color, new RectangleF(center.X - 4, center.Y - 1.5f, 2, 3));
        Polygon(graphics, color, center, (-2f, -1.5f), (1f, -4f), (1f, 4f), (-2f, 1.5f));

        var smoothing = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, 1f);
        graphics.DrawArc(pen, center.X - 1.5f, center.Y - 3f, 5f, 6f, -50f, 100f);
        graphics.SmoothingMode = smoothing;
    }

    public void DrawStatus(Graphics graphics, PlayerStatus status, Rectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        var center = new PointF(bounds.X + (bounds.Width / 2f), bounds.Y + (bounds.Height / 2f));
        switch (status)
        {
            case PlayerStatus.Playing:
                Polygon(graphics, LcdText, center, (-3f, -4f), (-3f, 4f), (4f, 0f));
                break;
            case PlayerStatus.Loading:
                Polygon(graphics, LcdDim, center, (-3f, -4f), (-3f, 4f), (4f, 0f));
                break;
            case PlayerStatus.Paused:
                Fill(graphics, LcdText, new RectangleF(center.X - 3.5f, center.Y - 3.5f, 2.5f, 7));
                Fill(graphics, LcdText, new RectangleF(center.X + 1f, center.Y - 3.5f, 2.5f, 7));
                break;
            case PlayerStatus.Stopped:
                Fill(graphics, LcdText, new RectangleF(center.X - 3.5f, center.Y - 3.5f, 7, 7));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "Nepoznato stanje.");
        }
    }

    public void DrawTimeGlyph(Graphics graphics, char glyph, Rectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        switch (glyph)
        {
            case ':':
                Fill(graphics, LcdText, new Rectangle(bounds.X + 3, bounds.Y + 3, 2, 2));
                Fill(graphics, LcdText, new Rectangle(bounds.X + 3, bounds.Y + 8, 2, 2));
                break;
            case '-':
                DrawSegments(graphics, bounds, SegmentG, LcdText);
                break;
            case ' ':
                DrawSegments(graphics, bounds, AllSegments, LcdGhost);
                break;
            case >= '0' and <= '9':
                DrawSegments(graphics, bounds, AllSegments, LcdGhost);
                DrawSegments(graphics, bounds, DigitSegments[glyph - '0'], LcdText);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(glyph), glyph, "LCD prikazuje samo cifre, minus, dvotačku i prazno mesto.");
        }
    }

    // Sličica se prvo nacrta u bitmapu veličine displeja (piksel po piksel, kao u Winampu), pa se uveća bez zamućenja.
    public void DrawVisualization(Graphics graphics, Rectangle bounds, VisualizationFrame? frame)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        if (frame is null || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        if (_visualizationBitmap is null || _visualizationBitmap.Size != bounds.Size)
        {
            _visualizationBitmap?.Dispose();
            _visualizationBitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            _visualizationPixels = new int[bounds.Width * bounds.Height];
        }

        VisualizationRasterizer.Render(frame, VisualizationColors, _visualizationPixels, bounds.Width, bounds.Height);

        var data = _visualizationBitmap.LockBits(new Rectangle(Point.Empty, bounds.Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (var y = 0; y < bounds.Height; y++)
            {
                Marshal.Copy(_visualizationPixels, y * bounds.Width, data.Scan0 + (y * data.Stride), bounds.Width);
            }
        }
        finally
        {
            _visualizationBitmap.UnlockBits(data);
        }

        var state = graphics.Save();
        try
        {
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(_visualizationBitmap, bounds);
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    public float MeasureTitle(Graphics graphics, string text)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(text);

        return text.Length == 0 ? 0 : graphics.MeasureString(text, _titleFont, PointF.Empty, _lineFormat).Width;
    }

    public void DrawTitleText(Graphics graphics, string text, Rectangle bounds, float x)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(text);

        DrawGlowingString(graphics, text, _titleFont, LcdText, new RectangleF(x, bounds.Y, UnboundedTextWidth, bounds.Height), _lineFormat);
    }

    public void DrawTransitionDisplay(Graphics graphics, Rectangle bounds, string weights, string clock, bool isPaused, bool isPressed)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(clock);

        // Pritisnut displej svetli, kao dugme; pauzirana tranzicija je prigušena.
        Fill(graphics, isPressed ? LcdPressed : Lcd, bounds);
        Bevel(graphics, bounds, WindowDark, WindowLight);

        var text = Rectangle.Inflate(bounds, -TextInset, 0);
        var color = isPaused ? LcdDim : LcdText;

        var clockWidth = clock.Length == 0 ? 0 : (int)Math.Ceiling(graphics.MeasureString(clock, _titleFont, PointF.Empty, _lineFormat).Width);
        if (clockWidth > 0)
        {
            DrawGlowingString(graphics, clock, _titleFont, color, text, _listRightFormat);
        }

        var weightsArea = Rectangle.FromLTRB(text.Left, text.Top, text.Right - clockWidth - (clockWidth > 0 ? TransitionGap : 0), text.Bottom);
        if (weights.Length > 0 && weightsArea.Width > 0)
        {
            DrawGlowingString(graphics, weights, _titleFont, color, weightsArea, _listLeftFormat);
        }
    }

    public void DrawSlider(Graphics graphics, SkinSlider slider, Rectangle track, Rectangle thumb, double fraction, bool isPressed)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        var groove = new Rectangle(track.X, track.Y + (track.Height / 2) - 2, track.Width, 4);
        Fill(graphics, Groove, groove);
        Bevel(graphics, groove, WindowDark, WindowLight);

        var thumbCenter = thumb.X + (thumb.Width / 2);
        switch (slider)
        {
            case SkinSlider.Volume:
                Fill(graphics, Lerp(VolumeLow, VolumeHigh, fraction), Rectangle.FromLTRB(groove.Left + 1, groove.Top + 1, thumbCenter, groove.Bottom - 1));
                break;
            case SkinSlider.Balance:
                var middle = groove.X + (groove.Width / 2);
                Fill(graphics, BalanceFill, Rectangle.FromLTRB(Math.Min(middle, thumbCenter), groove.Top + 1, Math.Max(middle, thumbCenter), groove.Bottom - 1));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(slider), slider, "Nepoznat slajder.");
        }

        DrawThumb(graphics, thumb, isPressed);
    }

    public void DrawPositionBar(Graphics graphics, Rectangle track, Rectangle? thumb, bool isPressed)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        var groove = new Rectangle(track.X, track.Y + (track.Height / 2) - 2, track.Width, 4);
        Fill(graphics, Groove, groove);
        Bevel(graphics, groove, WindowDark, WindowLight);

        if (thumb is not { } knob)
        {
            return;
        }

        Fill(graphics, PositionFill, Rectangle.FromLTRB(groove.Left + 1, groove.Top + 1, knob.X + (knob.Width / 2), groove.Bottom - 1));
        DrawThumb(graphics, knob, isPressed);
    }

    public void DrawWindowFrame(Graphics graphics, Rectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        Fill(graphics, Window, bounds);
        Bevel(graphics, bounds, WindowLight, WindowDark);
    }

    public void DrawWindowTitleBar(Graphics graphics, Rectangle bounds, string caption, bool isActive)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(caption);

        using (var brush = new LinearGradientBrush(
                   bounds,
                   isActive ? TitleActiveTop : TitleInactiveTop,
                   isActive ? TitleActiveBottom : TitleInactiveBottom,
                   LinearGradientMode.Vertical))
        {
            graphics.FillRectangle(brush, bounds);
        }

        Bevel(graphics, bounds, WindowLight, WindowDark);
        DrawCenteredText(graphics, caption, _captionFont, isActive ? CaptionText : GlyphPressed, bounds);
    }

    public void DrawWindowBackground(Graphics graphics, Rectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        Fill(graphics, Window, bounds);
    }

    public void DrawGlyphButton(Graphics graphics, Rectangle bounds, SkinGlyph glyph, bool isPressed)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        Fill(graphics, isPressed ? FacePressed : Face, bounds);
        Bevel(graphics, bounds, isPressed ? FaceDark : FaceLight, isPressed ? FaceLight : FaceDark);

        // Pritisnuto dugme "propada": znak se pomera za piksel.
        var shift = isPressed ? 1 : 0;
        var center = new PointF(bounds.X + (bounds.Width / 2f) + shift, bounds.Y + (bounds.Height / 2f) + shift);
        var color = isPressed ? GlyphPressed : Glyph;
        const float Arm = 3f;
        const float Bar = 1.4f;

        switch (glyph)
        {
            case SkinGlyph.Add:
                Fill(graphics, color, new RectangleF(center.X - Arm, center.Y - (Bar / 2), Arm * 2, Bar));
                Fill(graphics, color, new RectangleF(center.X - (Bar / 2), center.Y - Arm, Bar, Arm * 2));
                break;
            case SkinGlyph.Remove:
                Fill(graphics, color, new RectangleF(center.X - Arm, center.Y - (Bar / 2), Arm * 2, Bar));
                break;
            case SkinGlyph.Enqueue:
                // Strelica nadesno ispred tri crte spiska.
                Polygon(graphics, color, center, (-4.5f, -3f), (-4.5f, 3f), (-1.5f, 0f));
                Fill(graphics, color, new RectangleF(center.X, center.Y - 3, 4.5f, 1));
                Fill(graphics, color, new RectangleF(center.X, center.Y - 0.5f, 4.5f, 1));
                Fill(graphics, color, new RectangleF(center.X, center.Y + 2, 4.5f, 1));
                break;
            case SkinGlyph.Menu:
                Fill(graphics, color, new RectangleF(center.X - Arm, center.Y - 3, Arm * 2, 1));
                Fill(graphics, color, new RectangleF(center.X - Arm, center.Y - 0.5f, Arm * 2, 1));
                Fill(graphics, color, new RectangleF(center.X - Arm, center.Y + 2, Arm * 2, 1));
                break;
            case SkinGlyph.Clear:
                Cross(graphics, color, center);
                break;
            case SkinGlyph.Sort:
                // Tri crte sve kraće (redosled) i strelica nadole desno.
                Fill(graphics, color, new RectangleF(center.X - 5, center.Y - 3, 6, 1));
                Fill(graphics, color, new RectangleF(center.X - 5, center.Y - 0.5f, 4.5f, 1));
                Fill(graphics, color, new RectangleF(center.X - 5, center.Y + 2, 3, 1));
                Fill(graphics, color, new RectangleF(center.X + 2.5f, center.Y - 3.5f, 1, 5));
                Polygon(graphics, color, center, (1f, 1f), (5f, 1f), (3f, 3.5f));
                break;
            case SkinGlyph.Fullscreen:
                Corners(graphics, color, center, outward: true);
                break;
            case SkinGlyph.Windowed:
                Corners(graphics, color, center, outward: false);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(glyph), glyph, "Nepoznat simbol.");
        }
    }

    public void DrawTransitionToggle(Graphics graphics, Rectangle bounds, bool isOn, bool isPressed)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        Fill(graphics, isPressed ? FacePressed : Face, bounds);
        Bevel(graphics, bounds, isPressed ? FaceDark : FaceLight, isPressed ? FaceLight : FaceDark);

        // Lampica kao na dugmadima Shuffle i Repeat, ali veća i na sredini: kockica koja svetli dok tranzicija radi.
        const int Led = 6;
        var shift = isPressed ? 1 : 0;
        var led = new Rectangle(bounds.X + ((bounds.Width - Led) / 2) + shift, bounds.Y + ((bounds.Height - Led) / 2) + shift, Led, Led);
        Fill(graphics, isOn ? LedOn : LedOff, led);
        Bevel(graphics, led, WindowDark, isOn ? Color.White : FaceDark);
    }

    public void DrawTab(Graphics graphics, Rectangle bounds, string text, bool isSelected)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(text);

        // Izabrana kartica je u boji liste i otvorena prema njoj.
        Fill(graphics, isSelected ? ListBackground : TabInactive, bounds);
        Fill(graphics, isSelected ? FaceLight : WindowLight, new Rectangle(bounds.Left, bounds.Top, bounds.Width, 1));
        Fill(graphics, isSelected ? FaceLight : WindowLight, new Rectangle(bounds.Left, bounds.Top, 1, bounds.Height));
        Fill(graphics, WindowDark, new Rectangle(bounds.Right - 1, bounds.Top, 1, bounds.Height));
        if (!isSelected)
        {
            Fill(graphics, WindowDark, new Rectangle(bounds.Left, bounds.Bottom - 1, bounds.Width, 1));
        }

        var textArea = Rectangle.Inflate(bounds, -TextInset, 0);
        DrawListText(graphics, text, textArea, isSelected ? ListCurrentText : TabInactiveText, ListTextAlignment.Center, glow: false);
    }

    public void DrawListFrame(Graphics graphics, Rectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        Fill(graphics, ListBackground, bounds);
        Bevel(graphics, bounds, WindowDark, WindowLight);
    }

    public void DrawScrollBar(Graphics graphics, Rectangle track, Rectangle? thumb, bool isPressed)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        Fill(graphics, Groove, track);
        if (thumb is not { } knob)
        {
            return;
        }

        Fill(graphics, isPressed ? ThumbPressed : Thumb, knob);
        Bevel(graphics, knob, Color.White, FaceDark);

        // Hvataljka: dve vodoravne crte na sredini klizača.
        if (knob.Height > ScrollThumbGripInset * 4)
        {
            var middle = knob.Y + (knob.Height / 2);
            var gripWidth = Math.Max(1, knob.Width - (ScrollThumbGripInset * 2));
            Fill(graphics, FaceDark, new Rectangle(knob.X + ScrollThumbGripInset, middle - 1, gripWidth, 1));
            Fill(graphics, FaceDark, new Rectangle(knob.X + ScrollThumbGripInset, middle + 1, gripWidth, 1));
        }
    }

    public float MeasureListText(Graphics graphics, string text)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(text);

        return text.Length == 0 ? 0 : graphics.MeasureString(text, _listFont, PointF.Empty, _lineFormat).Width;
    }

    public Font CreateListFont(int zoom)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(zoom, 1);

        return new Font(_fontFamily, ListFontSize * zoom, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    /// <remarks>Tekst bojom liste (zeleno) ili trenutne pesme (belo) svetli; ostale boje (npr. prigušen tekst) ne.</remarks>
    public void DrawListText(Graphics graphics, string text, Rectangle bounds, Color color, ListTextAlignment alignment) =>
        DrawListText(graphics, text, bounds, color, alignment, glow: color == ListText || color == ListCurrentText);

    private void DrawListText(Graphics graphics, string text, Rectangle bounds, Color color, ListTextAlignment alignment, bool glow)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length == 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var format = alignment switch
        {
            ListTextAlignment.Left => _listLeftFormat,
            ListTextAlignment.Center => _listCenterFormat,
            ListTextAlignment.Right => _listRightFormat,
            _ => throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Nepoznato poravnanje."),
        };

        if (glow)
        {
            DrawGlowingString(graphics, text, _listFont, color, bounds, format);
            return;
        }

        using var brush = new SolidBrush(color);
        graphics.DrawString(text, _listFont, brush, bounds, format);
    }

    // Tekst koji svetli u mraku: aura iste boje oko slova, pa slova sa malo debljim linijama.
    private static void DrawGlowingString(Graphics graphics, string text, Font font, Color color, RectangleF bounds, StringFormat format)
    {
        using (var glow = new SolidBrush(Color.FromArgb(GlowAlpha, color)))
        {
            foreach (var (x, y) in GlowDirections)
            {
                graphics.DrawString(text, font, glow, OffsetBy(bounds, x * GlowOffset, y * GlowOffset), format);
            }
        }

        using var brush = new SolidBrush(color);
        graphics.DrawString(text, font, brush, bounds, format);
        graphics.DrawString(text, font, brush, OffsetBy(bounds, StrokeOffset, 0), format);
    }

    private static RectangleF OffsetBy(RectangleF bounds, float x, float y) => new(bounds.X + x, bounds.Y + y, bounds.Width, bounds.Height);

    public void Dispose()
    {
        _listFont.Dispose();
        _listLeftFormat.Dispose();
        _listCenterFormat.Dispose();
        _listRightFormat.Dispose();
        _titleFont.Dispose();
        _captionFont.Dispose();
        _labelFont.Dispose();
        _lineFormat.Dispose();
        _centeredFormat.Dispose();
        _visualizationBitmap?.Dispose();
    }

    private static (Font Title, Font Caption, Font Label, Font List) CreateFonts(string family) =>
    (
        new Font(family, TitleFontSize, FontStyle.Regular, GraphicsUnit.Pixel),
        new Font(family, CaptionFontSize, FontStyle.Bold, GraphicsUnit.Pixel),
        new Font(family, LabelFontSize, FontStyle.Bold, GraphicsUnit.Pixel),
        new Font(family, ListFontSize, FontStyle.Regular, GraphicsUnit.Pixel)
    );

    private static void Fill(Graphics graphics, Color color, Rectangle bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        using var brush = new SolidBrush(color);
        graphics.FillRectangle(brush, bounds);
    }

    private static void Fill(Graphics graphics, Color color, RectangleF bounds)
    {
        using var brush = new SolidBrush(color);
        graphics.FillRectangle(brush, bounds);
    }

    // Reljefna ivica od jednog piksela: gornja i leva u jednoj boji, donja i desna u drugoj.
    private static void Bevel(Graphics graphics, Rectangle bounds, Color topLeft, Color bottomRight)
    {
        Fill(graphics, topLeft, new Rectangle(bounds.Left, bounds.Top, bounds.Width, 1));
        Fill(graphics, topLeft, new Rectangle(bounds.Left, bounds.Top, 1, bounds.Height));
        Fill(graphics, bottomRight, new Rectangle(bounds.Left, bounds.Bottom - 1, bounds.Width, 1));
        Fill(graphics, bottomRight, new Rectangle(bounds.Right - 1, bounds.Top, 1, bounds.Height));
    }

    private static void DrawPanel(Graphics graphics, Rectangle bounds)
    {
        Fill(graphics, Lcd, bounds);
        Bevel(graphics, bounds, WindowDark, WindowLight);
    }

    private static void DrawThumb(Graphics graphics, Rectangle thumb, bool isPressed)
    {
        Fill(graphics, isPressed ? ThumbPressed : Thumb, thumb);
        Bevel(graphics, thumb, Color.White, FaceDark);

        // Hvataljka na sredini.
        var center = thumb.X + (thumb.Width / 2);
        Fill(graphics, FaceDark, new Rectangle(center - 1, thumb.Y + 3, 1, Math.Max(1, thumb.Height - 6)));
        Fill(graphics, FaceDark, new Rectangle(center + 1, thumb.Y + 3, 1, Math.Max(1, thumb.Height - 6)));
    }

    private static void DrawSegments(Graphics graphics, Rectangle cell, int segments, Color color)
    {
        for (var index = 0; index < Segments.Length; index++)
        {
            if ((segments & (1 << index)) == 0)
            {
                continue;
            }

            var segment = Segments[index];
            Fill(graphics, color, new Rectangle(cell.X + segment.X, cell.Y + segment.Y, segment.Width, segment.Height));
        }
    }

    // Kose ivice (trouglovi, X) se crtaju sa ublažavanjem; ostalo su pravougaonici na celim pikselima.
    private static void Polygon(Graphics graphics, Color color, PointF center, params (float X, float Y)[] points)
    {
        var smoothing = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(color);
        graphics.FillPolygon(brush, [.. points.Select(point => new PointF(center.X + point.X, center.Y + point.Y))]);
        graphics.SmoothingMode = smoothing;
    }

    private static void Cross(Graphics graphics, Color color, PointF center)
    {
        const float Arm = 2.5f;
        const float Thickness = 1.3f;

        var smoothing = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, Thickness);
        graphics.DrawLine(pen, center.X - Arm, center.Y - Arm, center.X + Arm, center.Y + Arm);
        graphics.DrawLine(pen, center.X - Arm, center.Y + Arm, center.X + Arm, center.Y - Arm);
        graphics.SmoothingMode = smoothing;
    }

    // Četiri ugla oko centra: okrenuti napolje (ceo ekran) ili unutra (nazad u prozor).
    private static void Corners(Graphics graphics, Color color, PointF center, bool outward)
    {
        const float Half = 4.5f;
        const float Arm = 2.5f;

        foreach (var (signX, signY) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
        {
            var cornerX = center.X + (signX * Half);
            var cornerY = center.Y + (signY * Half);

            // Ugao napolje leži na spoljnoj ivici; ugao unutra je pomeren ka centru i krakovi idu napolje.
            var tipX = outward ? cornerX : cornerX - (signX * Arm);
            var tipY = outward ? cornerY : cornerY - (signY * Arm);
            var armX = outward ? -signX : signX;
            var armY = outward ? -signY : signY;

            var left = Math.Min(tipX, tipX + (armX * Arm));
            var top = Math.Min(tipY, tipY + (armY * Arm));
            Fill(graphics, color, new RectangleF(left, tipY - (signY > 0 ? 1 : 0), Arm, 1));
            Fill(graphics, color, new RectangleF(tipX - (signX > 0 ? 1 : 0), top, 1, Arm));
        }
    }

    private static Color Lerp(Color from, Color to, double amount)
    {
        var t = Math.Clamp(amount, 0, 1);
        return Color.FromArgb(
            (int)Math.Round(from.R + ((to.R - from.R) * t)),
            (int)Math.Round(from.G + ((to.G - from.G) * t)),
            (int)Math.Round(from.B + ((to.B - from.B) * t)));
    }

    private static StringFormat CreateListFormat(StringAlignment alignment)
    {
        var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = alignment,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
        };
        format.FormatFlags |= StringFormatFlags.NoWrap;
        return format;
    }

    private void DrawCenteredText(Graphics graphics, string text, Font font, Color color, Rectangle bounds)
    {
        using var brush = new SolidBrush(color);
        graphics.DrawString(text, font, brush, bounds, _centeredFormat);
    }
}
