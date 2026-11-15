namespace VuknamP.UI.Visualization;

/// <summary>Let kroz zvezde: zvezde jure ka gledaocu i ostavljaju crtu; bas ubrzava let ("warp").</summary>
public sealed class StarfieldDrawer : IFeedbackDrawer
{
    private const float NearestDepth = 0.03f;
    private const float BaseSpeed = 0.25f;
    private const float BassSpeed = 1.6f;

    private readonly float[] _x;
    private readonly float[] _y;
    private readonly float[] _z;
    private readonly float _spin;
    private readonly Random _random = new();

    /// <param name="count">Broj zvezda.</param>
    /// <param name="spin">Okretanje oko pravca leta (radijana u sekundi).</param>
    public StarfieldDrawer(int count = 400, float spin = 0f)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        _x = new float[count];
        _y = new float[count];
        _z = new float[count];
        _spin = spin;
        for (var i = 0; i < count; i++)
        {
            Respawn(i, (float)_random.NextDouble());
        }
    }

    public void Draw(FeedbackVisualizer canvas, ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, float seconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var travel = (BaseSpeed + (bass * BassSpeed)) * seconds;
        var centerX = (canvas.Width - 1) / 2f;
        var centerY = (canvas.Height - 1) / 2f;
        var scale = Math.Max(canvas.Width, canvas.Height) * 0.5f;
        var (sin, cos) = MathF.SinCos((float)canvas.Time * _spin);

        for (var i = 0; i < _z.Length; i++)
        {
            var before = _z[i];
            _z[i] -= travel;
            if (_z[i] <= NearestDepth)
            {
                Respawn(i, 1f);
                continue;
            }

            var x = (_x[i] * cos) - (_y[i] * sin);
            var y = (_x[i] * sin) + (_y[i] * cos);
            canvas.DrawLine(
                centerX + (x * scale / before),
                centerY + (y * scale / before),
                centerX + (x * scale / _z[i]),
                centerY + (y * scale / _z[i]));
        }
    }

    private void Respawn(int index, float depth)
    {
        _x[index] = ((float)_random.NextDouble() * 2) - 1;
        _y[index] = ((float)_random.NextDouble() * 2) - 1;
        _z[index] = MathF.Max(NearestDepth * 2, depth);
    }
}
