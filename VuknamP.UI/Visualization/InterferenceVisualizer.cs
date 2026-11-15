namespace VuknamP.UI.Visualization;

/// <summary>
/// Interferencija: talasi iz nekoliko izvora koji kruže se sabiraju i poništavaju (moare šare); bas zgušnjava talase.
/// </summary>
public sealed class InterferenceVisualizer : FieldVisualizer
{
    private readonly int _sources;
    private readonly float _frequency;
    private readonly float[] _sourceX;
    private readonly float[] _sourceY;

    /// <param name="sources">Broj izvora talasa.</param>
    /// <param name="frequency">Gustina talasa.</param>
    public InterferenceVisualizer(VisualizerPalette palette, int width, int height, int sources, float frequency)
        : base(palette, width, height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sources, 1);

        _sources = sources;
        _frequency = frequency;
        _sourceX = new float[sources];
        _sourceY = new float[sources];
    }

    protected override void Update(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float seconds)
    {
        var width = FieldWidth;
        var height = FieldHeight;
        var size = Math.Min(width, height);
        var t = (float)Time;
        for (var i = 0; i < _sources; i++)
        {
            var angle = (t * (0.25f + (0.1f * i))) + (i * 2 * MathF.PI / _sources);
            _sourceX[i] = (width / 2f) + (size * 0.3f * MathF.Cos(angle));
            _sourceY[i] = (height / 2f) + (size * 0.3f * MathF.Sin(angle * 1.3f));
        }

        var k = _frequency * 60f / size * (1 + (Bass * 0.4f));
        var phase = t * 3f;
        var brightness = 0.75f + (Energy * 0.5f);
        var field = Field;
        var sources = _sources;
        Parallel.For(0, height, y =>
        {
            for (var x = 0; x < width; x++)
            {
                var sum = 0f;
                for (var i = 0; i < sources; i++)
                {
                    var dx = x - _sourceX[i];
                    var dy = y - _sourceY[i];
                    sum += MathF.Cos((MathF.Sqrt((dx * dx) + (dy * dy)) * k) - phase);
                }

                var value = (sum / sources * 0.5f) + 0.5f;
                field[(y * width) + x] = Math.Clamp(value * value * brightness, 0f, 1f);
            }
        });
    }
}
