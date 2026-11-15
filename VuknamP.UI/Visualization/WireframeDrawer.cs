namespace VuknamP.UI.Visualization;

/// <summary>Žičana 3D figura koja se okreće oko dve ose, u perspektivi; bas je naduvava, tok ostavlja trag.</summary>
public sealed class WireframeDrawer : IFeedbackDrawer
{
    private const float CameraDistance = 3.2f;
    private const float BaseSize = 0.28f;
    private const float BassPulse = 0.4f;

    private readonly WireModel _model;
    private readonly float _spin;
    private readonly (float X, float Y)[] _projected;

    /// <param name="spin">Brzina okretanja (1: obično).</param>
    public WireframeDrawer(WireModel model, float spin = 1f)
    {
        ArgumentNullException.ThrowIfNull(model);

        _model = model;
        _spin = spin;
        _projected = new (float, float)[model.Vertices.Count];
    }

    public void Draw(FeedbackVisualizer canvas, ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, float seconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var t = (float)canvas.Time * _spin;
        var (sinX, cosX) = MathF.SinCos(t * 0.7f);
        var (sinY, cosY) = MathF.SinCos((t * 0.45f) + (bass * 0.3f));
        var (sinZ, cosZ) = MathF.SinCos(t * 0.2f);
        var centerX = (canvas.Width - 1) / 2f;
        var centerY = (canvas.Height - 1) / 2f;
        var size = Math.Min(canvas.Width, canvas.Height) * BaseSize * (1 + (bass * BassPulse)) * CameraDistance;

        for (var i = 0; i < _model.Vertices.Count; i++)
        {
            var (x, y, z) = _model.Vertices[i];
            (y, z) = ((y * cosX) - (z * sinX), (y * sinX) + (z * cosX));
            (x, z) = ((x * cosY) + (z * sinY), (z * cosY) - (x * sinY));
            (x, y) = ((x * cosZ) - (y * sinZ), (x * sinZ) + (y * cosZ));
            var depth = z + CameraDistance;
            _projected[i] = (centerX + (x * size / depth), centerY + (y * size / depth));
        }

        foreach (var (from, to) in _model.Edges)
        {
            canvas.DrawLine(_projected[from].X, _projected[from].Y, _projected[to].X, _projected[to].Y);
        }
    }
}
