namespace VuknamP.UI.Visualization;

/// <summary>
/// Fraktalno drvo: grana se deli na dve kraće pod uglom koji prati srednje tonove, a cela krošnja se njiše; bas
/// produžava grane.
/// </summary>
public sealed class FractalTreeDrawer : IFeedbackDrawer
{
    private const int Depth = 9;
    private const float BranchRatio = 0.72f;
    private const float RadialBranches = 6;

    private readonly TreeLayout _layout;
    private FeedbackVisualizer? _canvas;
    private float _spread;
    private float _sway;

    public FractalTreeDrawer(TreeLayout layout) => _layout = layout;

    public void Draw(FeedbackVisualizer canvas, ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, float seconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var middle = 0f;
        if (!spectrum.IsEmpty)
        {
            for (var i = spectrum.Length / 4; i < spectrum.Length / 2; i++)
            {
                middle += spectrum[i];
            }

            middle /= Math.Max(1, spectrum.Length / 4);
        }

        _canvas = canvas;
        var t = (float)canvas.Time;
        _spread = 0.3f + (middle * 0.6f) + (MathF.Sin(t * 0.7f) * 0.08f);
        _sway = t;
        var size = Math.Min(canvas.Width, canvas.Height);
        var length = size * (1 + (bass * 0.25f));
        var bottom = canvas.Height - 1;

        switch (_layout)
        {
            case TreeLayout.Lone:
                Branch((canvas.Width - 1) / 2f, bottom, -MathF.PI / 2, length * 0.28f, Depth);
                break;
            case TreeLayout.Twin:
                Branch((canvas.Width - 1) * 0.25f, bottom, -MathF.PI / 2, length * 0.22f, Depth);
                Branch((canvas.Width - 1) * 0.75f, bottom, -MathF.PI / 2, length * 0.22f, Depth);
                break;
            default:
                for (var i = 0; i < RadialBranches; i++)
                {
                    var angle = (i * 2 * MathF.PI / RadialBranches) + (t * 0.15f);
                    Branch((canvas.Width - 1) / 2f, (canvas.Height - 1) / 2f, angle, length * 0.14f, Depth - 1);
                }

                break;
        }
    }

    private void Branch(float x, float y, float angle, float length, int depth)
    {
        if (depth == 0 || length < 1 || _canvas is null)
        {
            return;
        }

        var (sin, cos) = MathF.SinCos(angle);
        var endX = x + (cos * length);
        var endY = y + (sin * length);
        _canvas.DrawLine(x, y, endX, endY);

        var sway = MathF.Sin((_sway * 1.3f) + depth) * 0.06f;
        Branch(endX, endY, angle - _spread + sway, length * BranchRatio, depth - 1);
        Branch(endX, endY, angle + _spread + sway, length * BranchRatio, depth - 1);
    }
}
