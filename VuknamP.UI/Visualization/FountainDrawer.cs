namespace VuknamP.UI.Visualization;

/// <summary>
/// Čestice: izleću iz izvora (<see cref="FountainLayout"/>), padaju pod gravitacijom (osim vatrometa) i ostavljaju
/// crtu; bas određuje koliko ih izleti.
/// </summary>
public sealed class FountainDrawer : IFeedbackDrawer
{
    private const int MaxParticles = 700;
    private const float BaseRate = 50;
    private const float BassRate = 600;
    private const float Gravity = 0.9f;
    private const float MaxAge = 3f;

    private readonly FountainLayout _layout;
    private readonly float[] _x = new float[MaxParticles];
    private readonly float[] _y = new float[MaxParticles];
    private readonly float[] _vx = new float[MaxParticles];
    private readonly float[] _vy = new float[MaxParticles];
    private readonly float[] _age = new float[MaxParticles];
    private readonly bool[] _alive = new bool[MaxParticles];
    private readonly Random _random = new();
    private float _spawnDebt;
    private int _next;

    public FountainDrawer(FountainLayout layout) => _layout = layout;

    public void Draw(FeedbackVisualizer canvas, ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, float seconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var width = canvas.Width;
        var height = canvas.Height;
        _spawnDebt += (BaseRate + (BassRate * bass)) * seconds;
        while (_spawnDebt >= 1)
        {
            Spawn(width, height, bass);
            _spawnDebt--;
        }

        var gravity = _layout == FountainLayout.Fireworks ? 0 : Gravity * height;
        for (var i = 0; i < MaxParticles; i++)
        {
            if (!_alive[i])
            {
                continue;
            }

            var x = _x[i];
            var y = _y[i];
            _vy[i] += gravity * seconds;
            _x[i] += _vx[i] * seconds;
            _y[i] += _vy[i] * seconds;
            _age[i] += seconds;
            if (_age[i] > MaxAge || _y[i] > height + 2 || _x[i] < -2 || _x[i] > width + 2)
            {
                _alive[i] = false;
                continue;
            }

            canvas.DrawLine(x, y, _x[i], _y[i]);
        }
    }

    private void Spawn(int width, int height, float bass)
    {
        var i = _next;
        _next = (_next + 1) % MaxParticles;
        var speed = height * (0.7f + (0.5f * (float)_random.NextDouble()) + (bass * 0.4f));
        var spread = ((float)_random.NextDouble() - 0.5f) * 0.7f;
        float x, y, angle;
        switch (_layout)
        {
            case FountainLayout.Twin:
                var left = _random.Next(2) == 0;
                x = left ? width * 0.1f : width * 0.9f;
                y = height - 1;
                angle = (left ? -MathF.PI / 3 : -2 * MathF.PI / 3) + spread;
                break;
            case FountainLayout.Fireworks:
                x = (width - 1) / 2f;
                y = (height - 1) / 2f;
                angle = (float)_random.NextDouble() * 2 * MathF.PI;
                speed *= 0.5f;
                break;
            default:
                x = (width - 1) / 2f;
                y = height - 1;
                angle = (-MathF.PI / 2) + spread;
                break;
        }

        var (sin, cos) = MathF.SinCos(angle);
        _x[i] = x;
        _y[i] = y;
        _vx[i] = cos * speed;
        _vy[i] = sin * speed;
        _age[i] = 0;
        _alive[i] = true;
    }
}
