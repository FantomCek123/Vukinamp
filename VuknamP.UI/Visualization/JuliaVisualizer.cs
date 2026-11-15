namespace VuknamP.UI.Visualization;

/// <summary>
/// Julia fraktal (z → z² + c) čiji parametar c kruži oko zadate tačke, pa se oblik stalno preliva; bas ga gura dalje
/// po krugu i malo uvećava. Boja po glatkom broju koraka do bekstva; unutrašnjost je tamna.
/// </summary>
public sealed class JuliaVisualizer : FieldVisualizer
{
    private const float EscapeRadiusSquared = 4f;
    private const float ViewHeight = 3f;
    private const float BassPush = 0.6f;
    private const float BassZoom = 0.08f;

    private readonly float _centerX;
    private readonly float _centerY;
    private readonly float _orbitRadius;
    private readonly float _orbitSpeed;
    private readonly float _zoom;
    private readonly float _spin;
    private readonly int _maxIterations;

    /// <param name="centerX">Sredina kruga po kome ide c (realni deo).</param>
    /// <param name="centerY">Sredina kruga po kome ide c (imaginarni deo).</param>
    /// <param name="orbitRadius">Poluprečnik kruga po kome ide c.</param>
    /// <param name="orbitSpeed">Brzina kruženja (radijana u sekundi).</param>
    /// <param name="zoom">Uvećanje (1: vidi se ceo fraktal).</param>
    /// <param name="spin">Okretanje slike (radijana u sekundi).</param>
    public JuliaVisualizer(
        VisualizerPalette palette,
        int width,
        int height,
        float centerX,
        float centerY,
        float orbitRadius,
        float orbitSpeed,
        float zoom = 1f,
        float spin = 0f,
        int maxIterations = 48)
        : base(palette, width, height)
    {
        _centerX = centerX;
        _centerY = centerY;
        _orbitRadius = orbitRadius;
        _orbitSpeed = orbitSpeed;
        _zoom = zoom;
        _spin = spin;
        _maxIterations = maxIterations;
    }

    protected override void Update(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float seconds)
    {
        var angle = ((float)Time * _orbitSpeed) + (Bass * BassPush);
        var cx = _centerX + (_orbitRadius * MathF.Cos(angle));
        var cy = _centerY + (_orbitRadius * MathF.Sin(angle));
        var width = FieldWidth;
        var height = FieldHeight;
        var scale = ViewHeight / (_zoom * (1 + (Bass * BassZoom)) * height);
        var rotation = (float)Time * _spin;
        var cos = MathF.Cos(rotation);
        var sin = MathF.Sin(rotation);
        var brightness = 0.85f + (Energy * 0.5f);
        var field = Field;
        var maxIterations = _maxIterations;

        Parallel.For(0, height, y =>
        {
            var py = (y - (height / 2f)) * scale;
            for (var x = 0; x < width; x++)
            {
                var px = (x - (width / 2f)) * scale;
                var zx = (px * cos) - (py * sin);
                var zy = (px * sin) + (py * cos);
                var n = 0;
                var magnitude = (zx * zx) + (zy * zy);
                while (n < maxIterations && magnitude <= EscapeRadiusSquared)
                {
                    var next = (zx * zx) - (zy * zy) + cx;
                    zy = (2 * zx * zy) + cy;
                    zx = next;
                    magnitude = (zx * zx) + (zy * zy);
                    n++;
                }

                field[(y * width) + x] = n >= maxIterations ? 0f : FractalColor.Smooth(n, magnitude, maxIterations, brightness);
            }
        });
    }
}
