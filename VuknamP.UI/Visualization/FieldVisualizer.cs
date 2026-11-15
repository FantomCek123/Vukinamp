namespace VuknamP.UI.Visualization;

/// <summary>
/// Osnova vizualizatora koji svaku sličicu računaju iznova za svaki piksel (fraktali, plazma, tunel...): polje jačine
/// (0–1) u unutrašnjoj veličini, ili u manjoj (<see cref="Downscale"/>) kad je račun skup, pa se na kraju glatko uveća
/// i oboji paletom. Zvuk stiže ublažen (<see cref="Bass"/>, <see cref="Energy"/>, <see cref="Treble"/>), da slika ne
/// podrhtava.
/// </summary>
public abstract class FieldVisualizer : IVisualizer
{
    private const double MaxStepSeconds = 0.1;

    // Koliko brzo ublaženi zvuk prati pravi (po sekundi).
    private const float SmoothingRate = 6f;

    private bool _isSized;

    // Polje se pravi na prvu sličicu, kad je izvedena klasa gotova (veličina polja zavisi od Downscale).
    protected FieldVisualizer(VisualizerPalette palette, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 2);

        Palette = palette;
        Width = width;
        Height = height;
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Širina polja (unutrašnja širina podeljena sa <see cref="Downscale"/>).</summary>
    public int FieldWidth { get; private set; }

    public int FieldHeight { get; private set; }

    /// <summary>Jačina polja (0–1), red po red.</summary>
    public ReadOnlySpan<float> Intensity => Field;

    protected VisualizerPalette Palette { get; }

    protected float[] Field { get; private set; } = [];

    /// <summary>Vreme od početka, u sekundama.</summary>
    protected double Time { get; private set; }

    protected float Bass { get; private set; }

    /// <summary>Prosečna jačina celog spektra (0–1).</summary>
    protected float Energy { get; private set; }

    /// <summary>Jačina visokih tonova (gornja trećina spektra, 0–1).</summary>
    protected float Treble { get; private set; }

    /// <summary>Koliko puta je polje manje od slike (1: isto); skupi računi (fraktali) koriste 2.</summary>
    protected virtual int Downscale => 1;

    public void Resize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 2);

        Width = width;
        Height = height;
        _isSized = false;
    }

    public void Step(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, TimeSpan elapsed)
    {
        EnsureSized();
        var seconds = (float)Math.Clamp(elapsed.TotalSeconds, 0, MaxStepSeconds);
        Time += seconds;

        var energy = 0f;
        var treble = 0f;
        var trebleStart = spectrum.Length * 2 / 3;
        for (var i = 0; i < spectrum.Length; i++)
        {
            energy += spectrum[i];
            if (i >= trebleStart)
            {
                treble += spectrum[i];
            }
        }

        energy = spectrum.IsEmpty ? 0 : energy / spectrum.Length;
        treble = spectrum.Length - trebleStart <= 0 ? 0 : treble / (spectrum.Length - trebleStart);

        var follow = Math.Min(1f, seconds * SmoothingRate);
        Bass += (Math.Clamp(bass, 0f, 1f) - Bass) * follow;
        Energy += (energy - Energy) * follow;
        Treble += (treble - Treble) * follow;

        Update(waveform, spectrum, seconds);
    }

    /// <summary>Boji polje paletom; manje polje se bilinearno uveća na veličinu slike.</summary>
    public void Render(Span<int> pixels)
    {
        if (pixels.Length < Width * Height)
        {
            throw new ArgumentException("Premalo mesta za piksele.", nameof(pixels));
        }

        EnsureSized();
        Palette.Prepare(Time);
        if (Downscale == 1)
        {
            for (var i = 0; i < Field.Length; i++)
            {
                pixels[i] = Palette.Get(Field[i]);
            }

            return;
        }

        var scaleX = (float)(FieldWidth - 1) / Math.Max(1, Width - 1);
        var scaleY = (float)(FieldHeight - 1) / Math.Max(1, Height - 1);
        for (var y = 0; y < Height; y++)
        {
            var fy = y * scaleY;
            var y0 = (int)fy;
            var y1 = Math.Min(y0 + 1, FieldHeight - 1);
            var ty = fy - y0;
            for (var x = 0; x < Width; x++)
            {
                var fx = x * scaleX;
                var x0 = (int)fx;
                var x1 = Math.Min(x0 + 1, FieldWidth - 1);
                var tx = fx - x0;
                var top = Field[(y0 * FieldWidth) + x0] + ((Field[(y0 * FieldWidth) + x1] - Field[(y0 * FieldWidth) + x0]) * tx);
                var bottom = Field[(y1 * FieldWidth) + x0] + ((Field[(y1 * FieldWidth) + x1] - Field[(y1 * FieldWidth) + x0]) * tx);
                pixels[(y * Width) + x] = Palette.Get(top + ((bottom - top) * ty));
            }
        }
    }

    /// <summary>Računa novo polje (<see cref="Field"/>, <see cref="FieldWidth"/> × <see cref="FieldHeight"/>).</summary>
    protected abstract void Update(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float seconds);

    /// <summary>Posle promene veličine (tablice koje zavise od veličine polja).</summary>
    protected virtual void OnResize()
    {
    }

    private void EnsureSized()
    {
        if (_isSized)
        {
            return;
        }

        FieldWidth = Math.Max(2, Width / Downscale);
        FieldHeight = Math.Max(2, Height / Downscale);
        Field = new float[FieldWidth * FieldHeight];
        _isSized = true;
        OnResize();
    }
}
