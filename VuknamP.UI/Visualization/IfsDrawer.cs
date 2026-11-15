namespace VuknamP.UI.Visualization;

/// <summary>
/// IFS fraktal "igrom haosa": tačka skače po nasumično izabranim preslikavanjima i svaki skok se nacrta, pa se oblik
/// (paprat, Sierpinski, zmaj...) pojavljuje iz oblaka tačaka. Što je zvuk jači, više tačaka; fraktal se polako okreće
/// i pulsira sa basom.
/// </summary>
public sealed class IfsDrawer : IFeedbackDrawer
{
    private const int WarmupSteps = 20;
    private const int BoundsSamples = 20_000;
    private const float BasePointsPerFrame = 2500;
    private const float EnergyPointsPerFrame = 6000;
    private const float Fill = 0.85f;

    private readonly (float A, float B, float C, float D, float E, float F)[] _maps;
    private readonly float[] _cumulative;
    private readonly float _minX;
    private readonly float _minY;
    private readonly float _spanX;
    private readonly float _spanY;
    private readonly float _spin;
    private readonly Random _random = new();
    private float _x;
    private float _y;

    /// <param name="spin">Okretanje (radijana u sekundi).</param>
    public IfsDrawer(IfsKind kind, float spin = 0.1f)
    {
        var maps = GetMaps(kind);
        _maps = [.. maps.Select(map => (map.A, map.B, map.C, map.D, map.E, map.F))];
        _cumulative = new float[maps.Length];
        var total = maps.Sum(map => map.Probability);
        var sum = 0f;
        for (var i = 0; i < maps.Length; i++)
        {
            sum += maps[i].Probability / total;
            _cumulative[i] = sum;
        }

        _spin = spin;

        // Granice oblika: dovoljno tačaka da se oblik uklopi u prozor.
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (var i = 0; i < BoundsSamples; i++)
        {
            Jump();
            if (i < WarmupSteps)
            {
                continue;
            }

            minX = MathF.Min(minX, _x);
            maxX = MathF.Max(maxX, _x);
            minY = MathF.Min(minY, _y);
            maxY = MathF.Max(maxY, _y);
        }

        _minX = minX;
        _minY = minY;
        _spanX = MathF.Max(0.0001f, maxX - minX);
        _spanY = MathF.Max(0.0001f, maxY - minY);
    }

    public void Draw(FeedbackVisualizer canvas, ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, float seconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var energy = 0f;
        foreach (var level in spectrum)
        {
            energy += level;
        }

        energy = spectrum.IsEmpty ? 0 : energy / spectrum.Length;
        var frames = Math.Max(0.5f, seconds * 30);
        var points = (int)((BasePointsPerFrame + (EnergyPointsPerFrame * energy)) * frames);

        var centerX = (canvas.Width - 1) / 2f;
        var centerY = (canvas.Height - 1) / 2f;
        var scale = Math.Min(canvas.Width / _spanX, canvas.Height / _spanY) * Fill * (1 + (bass * 0.15f));
        var (sin, cos) = MathF.SinCos((float)canvas.Time * _spin);
        var middleX = _minX + (_spanX / 2);
        var middleY = _minY + (_spanY / 2);

        for (var i = 0; i < points; i++)
        {
            Jump();
            var x = (_x - middleX) * scale;
            var y = (middleY - _y) * scale;
            canvas.Light((int)(centerX + (x * cos) - (y * sin)), (int)(centerY + (x * sin) + (y * cos)), 1f);
        }
    }

    private static (float A, float B, float C, float D, float E, float F, float Probability)[] GetMaps(IfsKind kind)
    {
        switch (kind)
        {
            case IfsKind.Fern:
                return
                [
                    (0f, 0f, 0f, 0.16f, 0f, 0f, 0.01f),
                    (0.85f, 0.04f, -0.04f, 0.85f, 0f, 1.6f, 0.85f),
                    (0.2f, -0.26f, 0.23f, 0.22f, 0f, 1.6f, 0.07f),
                    (-0.15f, 0.28f, 0.26f, 0.24f, 0f, 0.44f, 0.07f),
                ];
            case IfsKind.SierpinskiTriangle:
                return
                [
                    (0.5f, 0f, 0f, 0.5f, 0f, 0f, 1f),
                    (0.5f, 0f, 0f, 0.5f, 0.5f, 0f, 1f),
                    (0.5f, 0f, 0f, 0.5f, 0.25f, 0.433f, 1f),
                ];
            case IfsKind.SierpinskiCarpet:
                var carpet = new List<(float, float, float, float, float, float, float)>();
                for (var i = 0; i < 3; i++)
                {
                    for (var j = 0; j < 3; j++)
                    {
                        if (i != 1 || j != 1)
                        {
                            carpet.Add((1 / 3f, 0f, 0f, 1 / 3f, i / 3f, j / 3f, 1f));
                        }
                    }
                }

                return [.. carpet];
            case IfsKind.Dragon:
                return
                [
                    (0.5f, -0.5f, 0.5f, 0.5f, 0f, 0f, 1f),
                    (-0.5f, -0.5f, 0.5f, -0.5f, 1f, 0f, 1f),
                ];
            case IfsKind.LevyCurve:
                return
                [
                    (0.5f, -0.5f, 0.5f, 0.5f, 0f, 0f, 1f),
                    (0.5f, 0.5f, -0.5f, 0.5f, 0.5f, 0.5f, 1f),
                ];
            default:
                // Pet preslikavanja ka temenima petougla, razmera 0,382 (zlatni presek).
                const float Ratio = 0.382f;
                var crystal = new (float, float, float, float, float, float, float)[5];
                for (var k = 0; k < 5; k++)
                {
                    var angle = (MathF.PI / 2) + (k * 2 * MathF.PI / 5);
                    crystal[k] = (Ratio, 0f, 0f, Ratio, (1 - Ratio) * MathF.Cos(angle), (1 - Ratio) * MathF.Sin(angle), 1f);
                }

                return crystal;
        }
    }

    private void Jump()
    {
        var pick = (float)_random.NextDouble();
        var index = 0;
        while (index < _cumulative.Length - 1 && pick > _cumulative[index])
        {
            index++;
        }

        var (a, b, c, d, e, f) = _maps[index];
        (_x, _y) = ((a * _x) + (b * _y) + e, (c * _x) + (d * _y) + f);
    }
}
