namespace VuknamP.UI.Visualization;

/// <summary>
/// Plazma: zbir talasa po x, y, dijagonali i krugu oko sredine koji se pomeraju; bas ubrzava krug. U "trakama" boja
/// kruži preko cele palete (psihodelično), inače se glatko preliva.
/// </summary>
public sealed class PlasmaVisualizer : FieldVisualizer
{
    private readonly float _frequency;
    private readonly float _speed;
    private readonly bool _bands;
    private float[] _distance = [];
    private float[] _rowWave = [];
    private float[] _columnWave = [];
    private float _ringPhase;

    /// <param name="frequency">Gustina talasa (veće: sitniji uzorak).</param>
    /// <param name="speed">Brzina kretanja.</param>
    /// <param name="bands">Boja kruži u trakama preko cele palete.</param>
    public PlasmaVisualizer(VisualizerPalette palette, int width, int height, float frequency, float speed, bool bands)
        : base(palette, width, height)
    {
        _frequency = frequency;
        _speed = speed;
        _bands = bands;
    }

    protected override void OnResize()
    {
        var width = FieldWidth;
        var height = FieldHeight;
        var unit = 100f / Math.Min(width, height);
        _distance = new float[width * height];
        _rowWave = new float[height];
        _columnWave = new float[width];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var dx = (x - (width / 2f)) * unit;
                var dy = (y - (height / 2f)) * unit;
                _distance[(y * width) + x] = MathF.Sqrt((dx * dx) + (dy * dy));
            }
        }
    }

    protected override void Update(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float seconds)
    {
        var width = FieldWidth;
        var height = FieldHeight;
        var unit = 100f / Math.Min(width, height);
        var t = (float)Time * _speed;
        var f = _frequency;
        _ringPhase += seconds * _speed * (1.5f + (Bass * 4f));

        for (var y = 0; y < height; y++)
        {
            _rowWave[y] = MathF.Sin((y * unit * f * 1.3f) - (t * 1.1f));
        }

        for (var x = 0; x < width; x++)
        {
            _columnWave[x] = MathF.Sin((x * unit * f) + t);
        }

        var ring = _ringPhase;
        var brightness = 0.7f + (Energy * 0.6f);
        var field = Field;
        var bands = _bands;
        Parallel.For(0, height, y =>
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width) + x;
                var value = _columnWave[x] + _rowWave[y]
                    + MathF.Sin((((x + y) * unit * f * 0.7f)) + (t * 0.6f))
                    + MathF.Sin((_distance[index] * f * 1.5f) - ring);
                field[index] = bands
                    ? 0.1f + (0.9f * Fraction((value * 0.25f) + (t * 0.05f)))
                    : Math.Clamp(((value * 0.125f) + 0.5f) * brightness, 0f, 1f);
            }
        });
    }

    private static float Fraction(float value) => value - MathF.Floor(value);
}
