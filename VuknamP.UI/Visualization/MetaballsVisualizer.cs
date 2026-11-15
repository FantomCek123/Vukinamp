namespace VuknamP.UI.Visualization;

/// <summary>
/// Metaball mrlje: nekoliko svetlih kugli koje plutaju po Lissajous putanjama i stapaju se kad se približe; veličina
/// svake prati svoj deo spektra.
/// </summary>
public sealed class MetaballsVisualizer : FieldVisualizer
{
    private const float EdgeStart = 0.3f;
    private const float EdgeWidth = 1.3f;

    private readonly int _count;
    private readonly float _speed;
    private readonly float[] _ballX;
    private readonly float[] _ballY;
    private readonly float[] _radiusSquared;

    /// <param name="count">Broj kugli.</param>
    /// <param name="speed">Brzina plutanja.</param>
    public MetaballsVisualizer(VisualizerPalette palette, int width, int height, int count, float speed)
        : base(palette, width, height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        _count = count;
        _speed = speed;
        _ballX = new float[count];
        _ballY = new float[count];
        _radiusSquared = new float[count];
    }

    protected override void Update(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float seconds)
    {
        var width = FieldWidth;
        var height = FieldHeight;
        var size = Math.Min(width, height);
        var t = (float)Time * _speed;

        for (var i = 0; i < _count; i++)
        {
            var band = spectrum.IsEmpty ? 0f : spectrum[Math.Min(spectrum.Length - 1, i * spectrum.Length / _count)];
            _ballX[i] = (width / 2f) + (width * 0.38f * MathF.Sin((t * (0.6f + (0.17f * i))) + (i * 1.7f)));
            _ballY[i] = (height / 2f) + (height * 0.38f * MathF.Cos((t * (0.5f + (0.13f * i))) + (i * 2.3f)));
            var radius = size * (0.09f + (0.08f * band) + (0.03f * Bass));
            _radiusSquared[i] = radius * radius;
        }

        var field = Field;
        var count = _count;
        Parallel.For(0, height, y =>
        {
            for (var x = 0; x < width; x++)
            {
                var sum = 0f;
                for (var i = 0; i < count; i++)
                {
                    var dx = x - _ballX[i];
                    var dy = y - _ballY[i];
                    sum += _radiusSquared[i] / ((dx * dx) + (dy * dy) + 1f);
                }

                // Puna unutar poluprečnika (zbir oko 1), meka ivica i slab sjaj oko nje; bliske kugle se stapaju.
                var value = Math.Clamp((sum - EdgeStart) / EdgeWidth, 0f, 1f);
                field[(y * width) + x] = value * value * (3 - (2 * value));
            }
        });
    }
}
