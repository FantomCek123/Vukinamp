namespace VukinamP.UI;

/// <summary>
/// Kratak opis dela prozora ispod miša (dugmad koja se crtaju sama, pa nisu posebne kontrole): pojavi se posle kratkog
/// zadržavanja ispod kursora, nestane kad miš ode sa tog dela, izađe iz prozora ili se klikne.
/// </summary>
internal sealed class HoverToolTip : IDisposable
{
    private const int ShowDelayMilliseconds = 400;
    private const int VisibleMilliseconds = 6000;
    private const int CursorOffset = 22;

    private readonly Control _owner;
    private readonly ToolTip _toolTip = new() { UseAnimation = false, UseFading = false };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = ShowDelayMilliseconds };
    private string? _text;
    private Point _point;

    public HoverToolTip(Control owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        _owner = owner;
        _timer.Tick += (_, _) => ShowNow();
    }

    /// <summary>Miš je na <paramref name="clientPoint"/> iznad dela sa opisom <paramref name="text"/> (prazno: bez opisa).</summary>
    public void Update(string? text, Point clientPoint)
    {
        if (string.Equals(text, _text, StringComparison.Ordinal))
        {
            return;
        }

        Hide();
        _text = string.IsNullOrEmpty(text) ? null : text;
        _point = clientPoint;
        if (_text is not null)
        {
            _timer.Start();
        }
    }

    public void Hide()
    {
        _timer.Stop();
        if (_text is not null)
        {
            _toolTip.Hide(_owner);
        }

        _text = null;
    }

    public void Dispose()
    {
        _timer.Dispose();
        _toolTip.Dispose();
    }

    private void ShowNow()
    {
        _timer.Stop();
        if (_text is not null && !_owner.IsDisposed && _owner.Visible)
        {
            _toolTip.Show(_text, _owner, _point.X, _point.Y + CursorOffset, VisibleMilliseconds);
        }
    }
}
