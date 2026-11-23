namespace VukinamP.UI.TransitionWindow;

/// <summary>
/// Klizač vremena tranzicije u sekundama. Dok korisnik vuče klizač (ili drži strelicu), javlja
/// <see cref="Tracking"/>, a tek kad pusti miš ili taster <see cref="Committed"/>: postavljanje vremena odbacuje
/// već izabranu sledeću pesmu, pa se ne šalje plejeru na svaki piksel.
/// </summary>
public sealed class TransitionTimeSlider : TrackBar
{
    // Poruka WM_HSCROLL koju roditelj vraća kontroli (reflect), i kodovi trackbar-a iz commctrl.h.
    private const int WmReflectHScroll = 0x2000 + 0x0114;
    private const int TbEndTrack = 8;
    private const int LowWordMask = 0xFFFF;

    private int _valueAtStart;

    public TransitionTimeSlider()
    {
        Minimum = 0;
        TickStyle = TickStyle.BottomRight;
    }

    /// <summary>Korisnik pomera klizač; vrednost još nije potvrđena.</summary>
    public event EventHandler? Tracking;

    /// <summary>Korisnik je završio pomeranje, a vrednost se promenila.</summary>
    public event EventHandler? Committed;

    /// <summary>Korisnik upravo pomera klizač; vrednost iz koda ga tada ne prepisuje.</summary>
    public bool IsInteracting { get; private set; }

    /// <summary>Postavlja vrednost iz koda (stanje plejera), osim dok korisnik pomera klizač.</summary>
    public void ShowValue(int value)
    {
        if (!IsInteracting)
        {
            Value = Math.Clamp(value, Minimum, Maximum);
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg != WmReflectHScroll)
        {
            base.WndProc(ref m);
            return;
        }

        var code = (int)(m.WParam.ToInt64() & LowWordMask);
        if (code != TbEndTrack && !IsInteracting)
        {
            _valueAtStart = Value;
            IsInteracting = true;
        }

        base.WndProc(ref m);

        if (code != TbEndTrack)
        {
            Tracking?.Invoke(this, EventArgs.Empty);
            return;
        }

        var changed = IsInteracting && Value != _valueAtStart;
        IsInteracting = false;
        if (changed)
        {
            Committed?.Invoke(this, EventArgs.Empty);
        }
    }

    // Točkić menja vrednost bez kodova pomeranja, pa je svaki korak odmah potvrđen.
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        var before = Value;
        base.OnMouseWheel(e);
        if (!IsInteracting && Value != before)
        {
            Committed?.Invoke(this, EventArgs.Empty);
        }
    }
}
