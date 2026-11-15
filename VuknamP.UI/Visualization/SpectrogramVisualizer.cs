namespace VuknamP.UI.Visualization;

/// <summary>
/// Spektrogram: istorija spektra koja teče (svaka sličica dodaje red), raspoređena kao vodopad, ogledalo ili krugovi
/// (<see cref="SpectrogramLayout"/>).
/// </summary>
public sealed class SpectrogramVisualizer : FieldVisualizer
{
    private const int Bands = VisualizationForm.SpectrumBands;

    private readonly SpectrogramLayout _layout;
    private float[] _history = [];
    private int _rows;
    private int _newest;
    private int[] _ageIndex = [];
    private float[] _bandPosition = [];

    public SpectrogramVisualizer(VisualizerPalette palette, int width, int height, SpectrogramLayout layout)
        : base(palette, width, height) => _layout = layout;

    protected override void OnResize()
    {
        var width = FieldWidth;
        var height = FieldHeight;
        _rows = _layout switch
        {
            SpectrogramLayout.Waterfall => height,
            SpectrogramLayout.Mirror => (height / 2) + 1,
            _ => (int)(MathF.Sqrt((width * width) + (height * height)) / 2) + 1,
        };
        _history = new float[_rows * Bands];
        _newest = 0;
        _ageIndex = new int[width * height];
        _bandPosition = new float[width * height];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width) + x;
                switch (_layout)
                {
                    case SpectrogramLayout.Waterfall:
                        _ageIndex[index] = height - 1 - y;
                        _bandPosition[index] = (float)x / width * (Bands - 1);
                        break;
                    case SpectrogramLayout.Mirror:
                        _ageIndex[index] = Math.Min(_rows - 1, Math.Abs(y - (height / 2)));
                        _bandPosition[index] = (float)x / width * (Bands - 1);
                        break;
                    default:
                        var dx = x - (width / 2f);
                        var dy = y - (height / 2f);
                        _ageIndex[index] = Math.Min(_rows - 1, (int)MathF.Sqrt((dx * dx) + (dy * dy)));

                        // Gore niski tonovi, dole visoki; levo i desno u ogledalu.
                        var angle = MathF.Abs(MathF.Atan2(dx, -dy)) / MathF.PI;
                        _bandPosition[index] = angle * (Bands - 1);
                        break;
                }
            }
        }
    }

    protected override void Update(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float seconds)
    {
        _newest = (_newest + 1) % _rows;
        var row = _history.AsSpan(_newest * Bands, Bands);
        for (var band = 0; band < Bands; band++)
        {
            row[band] = spectrum.IsEmpty ? 0f : spectrum[Math.Min(spectrum.Length - 1, band * spectrum.Length / Bands)];
        }

        var field = Field;
        var rows = _rows;
        var newest = _newest;
        var brightness = 0.9f + (Bass * 0.3f);
        for (var index = 0; index < field.Length; index++)
        {
            var historyRow = ((newest - _ageIndex[index]) % rows + rows) % rows;
            var position = _bandPosition[index];
            var low = (int)position;
            var high = Math.Min(low + 1, Bands - 1);
            var t = position - low;
            var start = historyRow * Bands;
            var level = _history[start + low] + ((_history[start + high] - _history[start + low]) * t);
            field[index] = Math.Clamp(level * brightness, 0f, 1f);
        }
    }
}
