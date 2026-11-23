using System.Drawing.Drawing2D;
using VukinamP.Playback.Transitions;

namespace VukinamP.UI.TransitionWindow;

/// <summary>
/// Grafikon težina plejlisti u vremenu: plejliste su naslagane trake (zbir je uvek 100%), pa uspravan presek u bilo
/// kom trenutku pokazuje udele. Ime plejliste stoji na njenom vrhu, a uspravna crta pokazuje trenutno vreme
/// tranzicije. Crta se ponovo samo kad se podaci ili položaj oznake promene.
/// </summary>
public sealed class TransitionChart : Control
{
    private const string EmptyText = TransitionText.NoPlaylists;

    // Mere u pikselima na 96 DPI.
    private const int LogicalDpi = 96;
    private const int Inset = 6;
    private const int MarkerHeadSize = 5;
    private const int AxisGap = 3;
    private const int TickLength = 3;
    private const int PixelsPerSample = 2;

    // Oznake na osi: početak, četvrtine i kraj.
    private const int AxisDivisions = 4;

    // Trake plejlisti; posle poslednje boje kreće ispočetka.
    private static readonly Color[] Palette =
    [
        Color.FromArgb(0x2E, 0x6F, 0xB7),
        Color.FromArgb(0xD0, 0x7A, 0x1E),
        Color.FromArgb(0x3C, 0x9A, 0x4E),
        Color.FromArgb(0xB0, 0x3A, 0x48),
        Color.FromArgb(0x7A, 0x52, 0xB3),
        Color.FromArgb(0x1F, 0x93, 0x96),
        Color.FromArgb(0x9C, 0x7A, 0x2A),
        Color.FromArgb(0x5E, 0x6B, 0x7D),
    ];

    private static readonly System.Text.CompositeFormat NameFormat = System.Text.CompositeFormat.Parse("{0} {1}");
    private static readonly Color BandText = Color.White;
    private static readonly Color MarkerOutline = Color.FromArgb(0x10, 0x10, 0x10);
    private static readonly Color MarkerFill = Color.White;

    private TransitionSchedule _schedule = TransitionSchedule.Default;
    private IReadOnlyList<string> _names = [];
    private double _markerFraction;

    // Uzorci se računaju ponovo samo kad se promeni kriva, broj plejlisti ili širina.
    private IReadOnlyList<IReadOnlyList<double>>? _samples;
    private int _sampledWidth;

    public TransitionChart()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
    }

    /// <summary>Broj plejlisti na grafikonu.</summary>
    public int PlaylistCount => _names.Count;

    /// <summary>Položaj oznake trenutnog vremena (0 početak, 1 kraj).</summary>
    public double MarkerFraction => _markerFraction;

    /// <summary>
    /// Tranzicija za prikaz: kriva i trajanje, imena plejlisti po redosledu i trenutno vreme (oznaka). Crta ponovo samo
    /// kad se nešto vidljivo promeni.
    /// </summary>
    public void SetData(TransitionSchedule schedule, IReadOnlyList<string> names, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(names);

        var marker = TransitionChartData.GetFraction(elapsed, schedule.Duration);
        var curveChanged = !Equals(schedule, _schedule) || !names.SequenceEqual(_names, StringComparer.Ordinal);
        if (curveChanged)
        {
            _schedule = schedule;
            _names = [.. names];
            _samples = null;
            _markerFraction = marker;
            Invalidate();
            return;
        }

        var plot = GetPlotArea();
        if (MarkerX(plot, marker) != MarkerX(plot, _markerFraction))
        {
            Invalidate();
        }

        _markerFraction = marker;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPaint(e);

        var graphics = e.Graphics;
        graphics.Clear(SystemColors.Window);
        ControlPaint.DrawBorder(graphics, ClientRectangle, SystemColors.ControlDark, ButtonBorderStyle.Solid);

        var plot = GetPlotArea();
        if (plot.Width <= 1 || plot.Height <= 1)
        {
            return;
        }

        if (_names.Count == 0)
        {
            TextRenderer.DrawText(graphics, EmptyText, Font, plot, SystemColors.GrayText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var samples = GetSamples(plot.Width);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        DrawBands(graphics, plot, samples);
        graphics.SmoothingMode = SmoothingMode.None;
        DrawNames(graphics, plot);
        DrawAxis(graphics, plot);
        DrawMarker(graphics, plot);
    }

    private int ToDevice(int logical) => logical * DeviceDpi / LogicalDpi;

    private Rectangle GetPlotArea()
    {
        var padding = ToDevice(Inset);
        var top = padding + ToDevice(MarkerHeadSize);
        var bottom = padding + Font.Height + ToDevice(AxisGap + TickLength);
        return Rectangle.FromLTRB(padding, top, Math.Max(padding, ClientSize.Width - padding), Math.Max(top, ClientSize.Height - bottom));
    }

    private static int MarkerX(Rectangle plot, double fraction) => plot.Left + (int)Math.Round(fraction * (plot.Width - 1));

    private IReadOnlyList<IReadOnlyList<double>> GetSamples(int width)
    {
        if (_samples is null || _sampledWidth != width)
        {
            var count = Math.Max(TransitionChartData.MinSamples, (width / PixelsPerSample) + 1);
            _samples = TransitionChartData.Sample(_schedule, _names.Count, count);
            _sampledWidth = width;
        }

        return _samples;
    }

    // Plejlista i je traka između zbira težina plejlisti pre nje i zbira zaključno sa njom; prva je na vrhu.
    private void DrawBands(Graphics graphics, Rectangle plot, IReadOnlyList<IReadOnlyList<double>> samples)
    {
        var last = samples.Count - 1;
        var lower = new double[samples.Count];
        for (var playlist = 0; playlist < _names.Count; playlist++)
        {
            var points = new PointF[samples.Count * 2];
            for (var index = 0; index < samples.Count; index++)
            {
                var x = plot.Left + ((float)index / last * plot.Width);
                var upper = lower[index] + samples[index][playlist];
                points[index] = new PointF(x, ToY(plot, lower[index]));
                points[(samples.Count * 2) - 1 - index] = new PointF(x, ToY(plot, upper));
                lower[index] = upper;
            }

            using var brush = new SolidBrush(Palette[playlist % Palette.Length]);
            graphics.FillPolygon(brush, points);
        }
    }

    private static float ToY(Rectangle plot, double cumulative) => plot.Top + (float)(cumulative * plot.Height);

    // Ime stoji na vrhu plejliste, gde ona zauzima celu visinu; širina je razmak do susednih vrhova.
    private void DrawNames(Graphics graphics, Rectangle plot)
    {
        var peaks = TransitionChartData.GetPeakFractions(_schedule, _names.Count);
        var spacing = _names.Count > 1 ? plot.Width / (_names.Count - 1) : plot.Width;
        for (var index = 0; index < _names.Count; index++)
        {
            var center = plot.Left + (int)Math.Round(peaks[index] * plot.Width);
            var bounds = Rectangle.Intersect(new Rectangle(center - (spacing / 2), plot.Top, spacing, plot.Height), plot);
            var text = string.Format(System.Globalization.CultureInfo.CurrentCulture, NameFormat, index + 1, _names[index]);
            TextRenderer.DrawText(
                graphics,
                text,
                Font,
                bounds,
                BandText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    private void DrawAxis(Graphics graphics, Rectangle plot)
    {
        using var pen = new Pen(SystemColors.ControlDark);
        graphics.DrawLine(pen, plot.Left, plot.Bottom, plot.Right - 1, plot.Bottom);

        var tickBottom = plot.Bottom + ToDevice(TickLength);
        var labelTop = tickBottom + ToDevice(AxisGap) - ToDevice(TickLength);
        for (var division = 0; division <= AxisDivisions; division++)
        {
            var fraction = (double)division / AxisDivisions;
            var x = MarkerX(plot, fraction);
            graphics.DrawLine(pen, x, plot.Bottom, x, tickBottom);

            var text = TransitionText.FormatAxis(_schedule.Duration * fraction);
            var size = TextRenderer.MeasureText(graphics, text, Font, Size.Empty, TextFormatFlags.NoPadding);
            var left = Math.Clamp(x - (size.Width / 2), plot.Left, Math.Max(plot.Left, plot.Right - size.Width));
            TextRenderer.DrawText(graphics, text, Font, new Point(left, labelTop), SystemColors.WindowText, TextFormatFlags.NoPadding);
        }
    }

    // Crta trenutnog vremena: bela sa tamnim obrubom (vidi se na svakoj boji trake) i trougao iznad grafikona.
    private void DrawMarker(Graphics graphics, Rectangle plot)
    {
        var x = MarkerX(plot, _markerFraction);
        using (var outline = new SolidBrush(MarkerOutline))
        {
            graphics.FillRectangle(outline, x - 1, plot.Top, 3, plot.Height);
        }

        using (var fill = new SolidBrush(MarkerFill))
        {
            graphics.FillRectangle(fill, x, plot.Top, 1, plot.Height);
        }

        var head = ToDevice(MarkerHeadSize);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var brush = new SolidBrush(MarkerOutline))
        {
            graphics.FillPolygon(brush, [new PointF(x - head, plot.Top - head), new PointF(x + head + 1, plot.Top - head), new PointF(x + 0.5f, plot.Top)]);
        }

        graphics.SmoothingMode = SmoothingMode.None;
    }
}
