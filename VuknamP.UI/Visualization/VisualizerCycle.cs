namespace VuknamP.UI.Visualization;

/// <summary>
/// Smenjuje vizualizatore u prozoru "Visualization" sam, bez izbora korisnika (zahtev korisnika: "da se menjaju na
/// svakih 10–15 sekundi, smooth tranzicija, korisnik ne može da ih bira", pa "neka ide od 10 do 30 s"): posle nasumičnog vremena između
/// <see cref="MinChangeInterval"/> i <see cref="MaxChangeInterval"/> prelazi na sledeći iz izmešanog redosleda (nijedan
/// se ne ponavlja dok se ne prikažu svi). Prelaz traje <see cref="TransitionDuration"/>: novi vizualizator preuzme sliku
/// starog (kad su oba vizualizatori sa tragom), oba rade, a boje se glatko pretapaju.
/// </summary>
public sealed class VisualizerCycle
{
    public static readonly TimeSpan MinChangeInterval = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan MaxChangeInterval = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan TransitionDuration = TimeSpan.FromSeconds(4);

    private const int ColorMask = 0xFF;
    private const int Opaque = unchecked((int)0xFF000000);

    private readonly IReadOnlyList<VisualizerDefinition> _presets;
    private readonly Random _random;
    private readonly Queue<int> _upcoming = new();
    private IVisualizer _current;
    private IVisualizer? _incoming;
    private int[] _incomingPixels = [];
    private int _currentIndex;
    private int _incomingIndex;
    private TimeSpan _sinceChange;
    private TimeSpan _nextChange;
    private TimeSpan _transition;

    public VisualizerCycle(IReadOnlyList<VisualizerDefinition> presets, int width, int height, Random random)
    {
        ArgumentNullException.ThrowIfNull(presets);
        ArgumentNullException.ThrowIfNull(random);
        if (presets.Count == 0)
        {
            throw new ArgumentException("Potreban je bar jedan vizualizator.", nameof(presets));
        }

        _presets = presets;
        _random = random;
        _currentIndex = TakeNext(previous: -1);
        _current = presets[_currentIndex].Create(width, height);
        _nextChange = PickInterval();
    }

    /// <summary>Vizualizator koji se prikazuje (za vreme prelaza: onaj na koji se prelazi).</summary>
    public VisualizerDefinition Current => _presets[CurrentIndex];

    public int CurrentIndex => _incoming is null ? _currentIndex : _incomingIndex;

    public int Width => _current.Width;

    public int Height => _current.Height;

    /// <summary>Prelaz sa jednog vizualizatora na drugi je u toku.</summary>
    public bool IsChanging => _incoming is not null;

    /// <summary>Koliko još do sledeće promene (posle završenog prelaza).</summary>
    public TimeSpan TimeUntilChange => _nextChange - _sinceChange;

    public void Resize(int width, int height)
    {
        _current.Resize(width, height);
        _incoming?.Resize(width, height);
    }

    public void Step(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, TimeSpan elapsed)
    {
        _sinceChange += elapsed;

        if (_incoming is null && _sinceChange >= _nextChange && _presets.Count > 1)
        {
            StartChange(TakeNext(_currentIndex));
        }

        _current.Step(waveform, spectrum, bass, elapsed);
        if (_incoming is not null)
        {
            _incoming.Step(waveform, spectrum, bass, elapsed);
            _transition += elapsed;
            if (_transition >= TransitionDuration)
            {
                _current = _incoming;
                _currentIndex = _incomingIndex;
                _incoming = null;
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

    private void StartChange(int index)
    {
        _incoming = _presets[index].Create(_current.Width, _current.Height);
        if (_incoming is FeedbackVisualizer incoming && _current is FeedbackVisualizer current)
        {
            incoming.CopyFrom(current);
        }
        _incomingIndex = index;
        _transition = TimeSpan.Zero;
        _sinceChange = TimeSpan.Zero;
        _nextChange = TransitionDuration + PickInterval();
    }

    private TimeSpan PickInterval() =>
        MinChangeInterval + ((MaxChangeInterval - MinChangeInterval) * _random.NextDouble());

    // Izmešan redosled svih; kad se potroši, meša se ponovo, a prvi u novom krugu nije onaj koji se upravo vidi.
    private int TakeNext(int previous)
    {
        if (_upcoming.Count == 0)
        {
            var order = Enumerable.Range(0, _presets.Count).ToArray();
            _random.Shuffle(order);
            if (order.Length > 1 && order[0] == previous)
            {
                (order[0], order[^1]) = (order[^1], order[0]);
            }

            foreach (var index in order)
            {
                _upcoming.Enqueue(index);
            }
        }

        return _upcoming.Dequeue();
    }
}
