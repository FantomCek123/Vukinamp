namespace VuknamP.UI.Visualization;

/// <summary>
/// Let kroz tunel: za svaki piksel dubina (1/udaljenost od sredine) i ugao, pa šara (<see cref="TunnelPattern"/>) koja
/// teče ka gledaocu i uvija se. Bas ubrzava let; sredina (daleko) je tamna.
/// </summary>
public sealed class TunnelVisualizer : FieldVisualizer
{
    private const float DepthScale = 0.35f;
    private const float TwoPi = 2 * MathF.PI;

    private readonly TunnelPattern _pattern;
    private readonly float _speed;
    private readonly float _twist;
    private readonly int _segments;
    private float[] _depth = [];
    private float[] _angle = [];
    private float[] _fog = [];
    private float _travel;

    /// <param name="speed">Brzina leta (dubine u sekundi).</param>
    /// <param name="twist">Uvijanje (okreta u sekundi).</param>
    /// <param name="segments">Koliko puta se šara ponavlja oko tunela.</param>
    public TunnelVisualizer(VisualizerPalette palette, int width, int height, TunnelPattern pattern, float speed, float twist, int segments)
        : base(palette, width, height)
    {
        _pattern = pattern;
        _speed = speed;
        _twist = twist;
        _segments = segments;
    }

    protected override void OnResize()
    {
        var width = FieldWidth;
        var height = FieldHeight;
        var size = Math.Min(width, height);
        _depth = new float[width * height];
        _angle = new float[width * height];
        _fog = new float[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var dx = x - (width / 2f);
                var dy = y - (height / 2f);
                var distance = MathF.Max(0.5f, MathF.Sqrt((dx * dx) + (dy * dy)));
                var index = (y * width) + x;
                _depth[index] = DepthScale * size / distance;
                _angle[index] = MathF.Atan2(dy, dx) / TwoPi;
                _fog[index] = Math.Clamp(distance / (size * 0.5f) * 1.3f, 0f, 1f);
            }
        }
    }

    protected override void Update(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float seconds)
    {
        _travel += seconds * _speed * (1 + (Bass * 2.5f));
        var travel = _travel;
        var twist = (float)Time * _twist;
        var segments = _segments;
        var pattern = _pattern;
        var brightness = 0.7f + (Energy * 0.6f);
        var field = Field;
        var height = FieldHeight;
        var width = FieldWidth;

        Parallel.For(0, height, y =>
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width) + x;
                var u = _depth[index] + travel;
                var v = (_angle[index] * segments) + twist;
                var value = pattern switch
                {
                    TunnelPattern.Rings => 0.5f + (0.5f * MathF.Cos(TwoPi * u * 2)),
                    TunnelPattern.Checker => ((((int)MathF.Floor(u * 4)) + ((int)MathF.Floor(v))) & 1) == 0 ? 1f : 0.3f,
                    TunnelPattern.Spiral => 0.5f + (0.5f * MathF.Sin(TwoPi * ((u * 2) + v))),
                    TunnelPattern.Stripes => (0.5f + (0.5f * MathF.Sin(TwoPi * v))) * (0.6f + (0.4f * MathF.Sin(TwoPi * u))),
                    _ => 0.5f + (0.5f * MathF.Sin(TwoPi * ((u * 3) + (0.3f * MathF.Sin(TwoPi * v))))),
                };
                field[index] = Math.Clamp(value * _fog[index] * brightness, 0f, 1f);
            }
        });
    }
}
