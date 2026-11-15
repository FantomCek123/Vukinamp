namespace VuknamP.UI.Visualization;

/// <summary>
/// Smenjuje vizualizatore u prozoru "Visualization", kao Winamp vizualizacije: sam prelazi na nasumičan drugi posle
/// <see cref="AutoChangeInterval"/> (ili ručno: <see cref="Next"/>, <see cref="Previous"/>, <see cref="Select"/>).
/// Prelaz traje <see cref="TransitionDuration"/>: novi vizualizator preuzme sliku starog i boje se pretope, a ime
/// novog se vidi <see cref="CaptionDuration"/>.
/// </summary>
public sealed class VisualizerCycle
{
    public static readonly TimeSpan TransitionDuration = TimeSpan.FromSeconds(2);

    public static readonly TimeSpan CaptionDuration = TimeSpan.FromSeconds(3);

    private const int ColorMask = 0xFF;
    private const int Opaque = unchecked((int)0xFF000000);

    private readonly IReadOnlyList<VisualizerPreset> _presets;
    private readonly Random _random;
    private FeedbackVisualizer _current;
    private FeedbackVisualizer? _incoming;
    private int[] _incomingPixels = [];
    private int _currentIndex;
    private int _incomingIndex;
    private TimeSpan _sinceChange;
    private TimeSpan _transition;

    public VisualizerCycle(IReadOnlyList<VisualizerPreset> presets, int startIndex, int width, int height, Random random)
    {
        ArgumentNullException.ThrowIfNull(presets);
        ArgumentNullException.ThrowIfNull(random);
        if (presets.Count == 0)
        {
            throw new ArgumentException("Potreban je bar jedan vizualizator.", nameof(presets));
        }

        _presets = presets;
        _random = random;
        _currentIndex = Math.Clamp(startIndex, 0, presets.Count - 1);
        _current = new FeedbackVisualizer(presets[_currentIndex], width, height);
        _sinceChange = TimeSpan.Zero;
    }

    /// <summary>Posle koliko vremena se vizualizator sam menja; null: ne menja se sam.</summary>
    public TimeSpan? AutoChangeInterval { get; set; }

    /// <summary>Vizualizator koji se prikazuje (za vreme prelaza: onaj na koji se prelazi).</summary>
    public VisualizerPreset Current => _presets[CurrentIndex];

    public int CurrentIndex => _incoming is null ? _currentIndex : _incomingIndex;

    public int Width => _current.Width;

    public int Height => _current.Height;

    /// <summary>Prelaz sa jednog vizualizatora na drugi je u toku.</summary>
    public bool IsChanging => _incoming is not null;

    /// <summary>Ime vizualizatora dok je tek izabran (prvih <see cref="CaptionDuration"/>); inače null.</summary>
    public string? Caption => _sinceChange < CaptionDuration ? Current.Name : null;

    /// <summary>
    /// Ponovo pokazuje ime trenutnog vizualizatora (kad se prozor otvori); i odbrojavanje do sledeće promene kreće
    /// ispočetka.
    /// </summary>
    public void ShowCaption() => _sinceChange = TimeSpan.Zero;

    public void Resize(int width, int height)
    {
        _current.Resize(width, height);
        _incoming?.Resize(width, height);
    }

    public void Next() => Select((CurrentIndex + 1) % _presets.Count);

    public void Previous() => Select((CurrentIndex - 1 + _presets.Count) % _presets.Count);

    /// <summary>Prelazi na vizualizator <paramref name="index"/> (isti kao trenutni: ne radi ništa).</summary>
    public void Select(int index)
    {
        index = Math.Clamp(index, 0, _presets.Count - 1);
        if (index == CurrentIndex)
        {
            return;
        }

        FinishChange();
        _incoming = new FeedbackVisualizer(_presets[index], _current.Width, _current.Height);
        _incoming.CopyFrom(_current);
        _incomingIndex = index;
        _transition = TimeSpan.Zero;
        _sinceChange = TimeSpan.Zero;
    }

    public void Step(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, TimeSpan elapsed)
    {
        _sinceChange += elapsed;

        if (_incoming is null && AutoChangeInterval is { } interval && _sinceChange >= interval && _presets.Count > 1)
        {
            // Nasumičan drugi, ne isti kao trenutni.
            var next = _random.Next(_presets.Count - 1);
            Select(next >= _currentIndex ? next + 1 : next);
        }

        _current.Step(waveform, spectrum, bass, elapsed);
        if (_incoming is not null)
        {
            _incoming.Step(waveform, spectrum, bass, elapsed);
            _transition += elapsed;
            if (_transition >= TransitionDuration)
            {
                FinishChange();
            }
        }
    }

    /// <summary>Boji sliku u piksele (ARGB); za vreme prelaza pretapa stari i novi vizualizator.</summary>
    public void Render(Span<int> pixels)
    {
        _current.Render(pixels);
        if (_incoming is null)
        {
            return;
        }

        var length = _current.Width * _current.Height;
        if (_incomingPixels.Length != length)
        {
            _incomingPixels = new int[length];
        }

        _incoming.Render(_incomingPixels);

        // Glatko: sporo na početku i kraju.
        var t = Math.Clamp(_transition / TransitionDuration, 0, 1);
        var weight = (int)Math.Round(t * t * (3 - (2 * t)) * 256);
        for (var i = 0; i < length; i++)
        {
            pixels[i] = Blend(pixels[i], _incomingPixels[i], weight);
        }
    }

    private static int Blend(int from, int to, int weight)
    {
        var r = Mix((from >> 16) & ColorMask, (to >> 16) & ColorMask, weight);
        var g = Mix((from >> 8) & ColorMask, (to >> 8) & ColorMask, weight);
        var b = Mix(from & ColorMask, to & ColorMask, weight);
        return Opaque | (r << 16) | (g << 8) | b;
    }

    private static int Mix(int from, int to, int weight) => from + (((to - from) * weight) >> 8);

    private void FinishChange()
    {
        if (_incoming is null)
        {
            return;
        }

        _current = _incoming;
        _currentIndex = _incomingIndex;
        _incoming = null;
    }
}
