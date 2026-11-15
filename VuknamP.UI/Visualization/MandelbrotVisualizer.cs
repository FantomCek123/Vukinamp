namespace VuknamP.UI.Visualization;

/// <summary>
/// Zumiranje u Mandelbrot fraktal (ili "Burning ship") ka zanimljivoj tački na ivici: uvećanje raste do oko
/// sto hiljada puta pa se vraća (bez skoka), a broj koraka raste sa uvećanjem. Boja kruži u trakama koje teku, bas
/// ih ubrzava. Računa se u pola veličine (skupo).
/// </summary>
public sealed class MandelbrotVisualizer : FieldVisualizer
{
    private const double EscapeRadiusSquared = 4;
    private const double ViewHeight = 3;
    private const double DeepestZoom = 1e5;
    private const int MinIterations = 60;
    private const int MaxIterations = 220;
    private const double IterationsPerDecade = 30;

    private readonly double _targetX;
    private readonly double _targetY;
    private readonly double _cycleSeconds;
    private readonly bool _burningShip;
    private double _phase;

    /// <param name="targetX">Tačka u koju se zumira (realni deo).</param>
    /// <param name="targetY">Tačka u koju se zumira (imaginarni deo).</param>
    /// <param name="cycleSeconds">Koliko traje zumiranje do najdubljeg (pa isto toliko nazad).</param>
    /// <param name="burningShip">Varijanta "Burning ship" (apsolutne vrednosti pre kvadriranja).</param>
    public MandelbrotVisualizer(
        VisualizerPalette palette,
        int width,
        int height,
        double targetX,
        double targetY,
        double cycleSeconds = 25,
        bool burningShip = false)
        : base(palette, width, height)
    {
        _targetX = targetX;
        _targetY = targetY;
        _cycleSeconds = cycleSeconds;
        _burningShip = burningShip;
    }

    protected override int Downscale => 2;

    protected override void Update(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float seconds)
    {
        // Tamo-nazad: uvećanje raste pa opada, bez skoka na početak.
        var position = Time % (2 * _cycleSeconds);
        var progress = (position < _cycleSeconds ? position : (2 * _cycleSeconds) - position) / _cycleSeconds;
        var zoom = Math.Pow(DeepestZoom, progress);
        var maxIterations = (int)Math.Clamp(MinIterations + (IterationsPerDecade * Math.Log10(zoom)), MinIterations, MaxIterations);
        _phase += seconds * (0.8 + (Bass * 2.5));

        var width = FieldWidth;
        var height = FieldHeight;
        var scale = ViewHeight / (zoom * height);
        var brightness = 0.8f + (Energy * 0.5f);
        var phase = _phase;
        var field = Field;
        var burningShip = _burningShip;
        var targetX = _targetX;
        var targetY = _targetY;

        Parallel.For(0, height, y =>
        {
            var cy = targetY + ((y - (height / 2.0)) * scale);
            for (var x = 0; x < width; x++)
            {
                var cx = targetX + ((x - (width / 2.0)) * scale);
                double zx = 0, zy = 0, magnitude = 0;
                var n = 0;
                while (n < maxIterations && magnitude <= EscapeRadiusSquared)
                {
                    if (burningShip)
                    {
                        zx = Math.Abs(zx);
                        zy = Math.Abs(zy);
                    }

                    var next = (zx * zx) - (zy * zy) + cx;
                    zy = (2 * zx * zy) + cy;
                    zx = next;
                    magnitude = (zx * zx) + (zy * zy);
                    n++;
                }

                field[(y * width) + x] = n >= maxIterations ? 0f : FractalColor.Banded(n, magnitude, phase, brightness);
            }
        });
    }
}
