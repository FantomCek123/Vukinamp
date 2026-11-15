namespace VuknamP.UI.Visualization;

/// <summary>
/// Motor vizualizatora prozora "Visualization" (zahtev korisnika: kao vizualizacije u Winampu, koje se menjaju):
/// klasična "povratna sprega" (feedback). Svaka sličica = prethodna, uzorkovana sa malo pomerenog mesta i potamnjena,
/// plus nov oblik od zvuka (<see cref="VisualizerPreset.Shape"/>). Tok (širenje, okretanje, podizanje, vrtlozi) i boje
/// zadaje <see cref="VisualizerPreset"/>, pa jedan motor daje različite vizualizatore.
/// </summary>
/// <remarks>
/// Računa se u maloj slici jačine (0–1 po pikselu), koja se na kraju boji paletom i rasteže na prozor. Vrtlozi su
/// sinusi koji zavise samo od reda ili samo od kolone (tablice po sličici). Talas se sam prilagođava pesmi (prati
/// nedavni vrh), a spektar se crta kakav jeste (0–1). Redovi toka se računaju paralelno.
/// </remarks>
public sealed class FeedbackVisualizer : IVisualizer
{
    private const double ReferenceFrameSeconds = 1.0 / 30;
    private const double MaxStepSeconds = 0.1;

    private const float EnvelopeFloor = 0.15f;
    private const float MinWavePeak = 0.08f;
    private const float WavePeakDecayPerFrame = 0.97f;
    private const float GlowIntensity = 0.55f;
    private const int SmoothingRadius = 2;

    // Krug i zraci: osnovni poluprečnik i dužina zraka kao deo manje stranice; Lissajous: kašnjenje kao deo talasa.
    private const float RingRadius = 0.22f;
    private const float RayLength = 0.25f;
    private const float LissajousDelay = 0.25f;

    // Stubići pri dnu: najveća visina kao deo visine slike i jačina unutrašnjosti stubića.
    private const float BarHeight = 0.55f;
    private const float BarFill = 0.75f;

    // Spirala: broj okreta; varnice: najviše po sličici od basa i od celog spektra.
    private const float SpiralTurns = 3;
    private const float MaxBassSparks = 140;
    private const float MaxSpectrumSparks = 90;
    private const int SparkRadius = 2;

    private readonly Random _random = new();
    private readonly IFeedbackDrawer? _drawer;

    private float[] _current = [];
    private float[] _next = [];
    private float[] _rowShift = [];
    private float[] _columnShift = [];
    private float[] _envelope = [];
    private float[] _wave = [];
    private float[] _smoothed = [];
    private double _time;
    private float _wavePeak = MinWavePeak;

    public FeedbackVisualizer(VisualizerPreset preset, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(preset);

        Preset = preset;
        Palette = preset.CreatePalette();
        _drawer = preset.CreateDrawer?.Invoke();
        Resize(width, height);
    }

    /// <summary>Vreme od početka, u sekundama (za crtače).</summary>
    public double Time => _time;

    public VisualizerPreset Preset { get; }

    public VisualizerPalette Palette { get; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Jačina piksela (0–1), red po red.</summary>
    public ReadOnlySpan<float> Intensity => _current;

    /// <summary>Nova veličina unutrašnje slike; slika se briše.</summary>
    public void Resize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 2);

        Width = width;
        Height = height;
        _current = new float[width * height];
        _next = new float[width * height];
        _rowShift = new float[height];
        _columnShift = new float[width];
        _envelope = new float[width];
        _wave = new float[width];
        _smoothed = new float[width];

        for (var x = 0; x < width; x++)
        {
            _envelope[x] = EnvelopeFloor + ((1 - EnvelopeFloor) * MathF.Abs(MathF.Sin(2 * MathF.PI * x / (width - 1))));
        }
    }

    /// <summary>Preuzima sliku drugog vizualizatora iste veličine (prelaz sa jednog na drugi bez prazne slike).</summary>
    public void CopyFrom(FeedbackVisualizer other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (other.Width == Width && other.Height == Height)
        {
            other._current.CopyTo(_current, 0);
        }
    }

    /// <summary>
    /// Jedna sličica posle <paramref name="elapsed"/>. <paramref name="waveform"/> (−1–1) je prazan kad se ništa ne
    /// čuje (tada slika samo nestaje); <paramref name="spectrum"/> su opsezi 0–1 od niskih ka visokim;
    /// <paramref name="bass"/> je jačina niskih tonova (0–1).
    /// </summary>
    public void Step(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, TimeSpan elapsed)
    {
        var seconds = Math.Clamp(elapsed.TotalSeconds, 0, MaxStepSeconds);
        var frames = (float)(seconds / ReferenceFrameSeconds);
        _time += seconds;
        bass = Math.Clamp(bass, 0f, 1f);

        Flow(frames, bass);
        (_current, _next) = (_next, _current);

        if (waveform.IsEmpty)
        {
            return;
        }

        if (_drawer is not null)
        {
            _drawer.Draw(this, waveform, spectrum, bass, (float)seconds);
            return;
        }

        switch (Preset.Shape)
        {
            case WaveShape.Horizontal:
                DrawHorizontal(waveform, frames);
                break;
            case WaveShape.Circle:
                DrawCircle(waveform, frames);
                break;
            case WaveShape.SpectrumRing:
                DrawSpectrumRing(spectrum);
                break;
            case WaveShape.Lissajous:
                DrawLissajous(waveform, frames);
                break;
            case WaveShape.SpectrumBars:
                DrawSpectrumBars(spectrum);
                break;
            case WaveShape.Vertical:
                DrawVertical(waveform, frames);
                break;
            case WaveShape.Spiral:
                DrawSpiral(waveform, frames);
                break;
            case WaveShape.Sparks:
                DrawSparks(spectrum, bass, frames);
                break;
            case WaveShape.Cross:
                DrawHorizontal(waveform, frames);
                DrawVertical(waveform, frames);
                break;
            case WaveShape.DoubleWave:
                DrawHorizontal(waveform, frames, center: 1 / 3f, sign: 1);
                DrawHorizontal(waveform, frames, center: 2 / 3f, sign: -1);
                break;
        }
    }

    /// <summary>Boji sliku paletom u piksele (ARGB, red po red).</summary>
    public void Render(Span<int> pixels)
    {
        if (pixels.Length < _current.Length)
        {
            throw new ArgumentException("Premalo mesta za piksele.", nameof(pixels));
        }

        Palette.Prepare(_time);
        for (var i = 0; i < _current.Length; i++)
        {
            pixels[i] = Palette.Get(_current[i]);
        }
    }

    // Nova slika uzorkuje staru sa mesta odakle je sadržaj "došao": bliže sredini kod širenja, zakrenuto kod
    // okretanja, niže kod podizanja; uz vrtloge i slabljenje.
    private void Flow(float frames, float bass)
    {
        var preset = Preset;
        var width = Width;
        var height = Height;
        var centerX = (width - 1) / 2f;
        var centerY = (height - 1) / 2f;
        var radial = 1 - ((preset.RadialZoom + (preset.BassRadialZoom * bass)) * frames);
        var zoomX = radial * (1 - (preset.HorizontalZoom * frames));
        var zoomY = radial * (1 - ((preset.VerticalZoom + (preset.BassVerticalZoom * bass)) * frames));
        var angle = preset.Rotation * frames;
        var cos = MathF.Cos(angle);
        var sin = MathF.Sin(angle);
        var rise = (preset.Rise + (preset.BassRise * bass)) * frames * height;
        var drift = preset.Drift * frames * width;
        var decay = MathF.Pow(preset.Decay, frames);
        var turbulence = (preset.Turbulence + (preset.BassTurbulence * bass)) * frames;
        var time = (float)_time;

        for (var y = 0; y < height; y++)
        {
            _rowShift[y] = turbulence * ((MathF.Sin((y * 0.11f) + (time * 1.3f)) * 0.7f) + (MathF.Sin((y * 0.037f) - (time * 0.7f)) * 0.5f));
        }

        for (var x = 0; x < width; x++)
        {
            _columnShift[x] = turbulence * ((MathF.Sin((x * 0.06f) - (time * 1.1f)) * 0.8f) + (MathF.Sin((x * 0.021f) + (time * 0.5f)) * 0.6f));
        }

        var source = _current;
        var target = _next;
        Parallel.For(0, height, y =>
        {
            var row = y * width;
            var dy = y - centerY;
            for (var x = 0; x < width; x++)
            {
                var dx = x - centerX;
                var sx = centerX + (((dx * cos) + (dy * sin)) * zoomX) + _rowShift[y] - drift;
                var sy = centerY + (((dy * cos) - (dx * sin)) * zoomY) + _columnShift[x] + rise;
                target[row + x] = Sample(source, width, height, sx, sy) * decay;
            }
        });
    }

    private static float Sample(float[] source, int width, int height, float x, float y)
    {
        if (x < 0 || y < 0 || x > width - 1 || y > height - 1)
        {
            return 0f;
        }

        var x0 = (int)x;
        var y0 = (int)y;
        var x1 = Math.Min(x0 + 1, width - 1);
        var y1 = Math.Min(y0 + 1, height - 1);
        var fx = x - x0;
        var fy = y - y0;
        var top = source[(y0 * width) + x0] + ((source[(y0 * width) + x1] - source[(y0 * width) + x0]) * fx);
        var bottom = source[(y1 * width) + x0] + ((source[(y1 * width) + x1] - source[(y1 * width) + x0]) * fx);
        return top + ((bottom - top) * fy);
    }

    // Talas raspoređen na širinu slike, ispeglan pokretnim prosekom i podeljen nedavnim vrhom (−1–1 za pesmu).
    private ReadOnlySpan<float> PrepareWave(ReadOnlySpan<float> waveform, float frames)
    {
        var width = Width;
        for (var x = 0; x < width; x++)
        {
            _wave[x] = waveform[(int)((long)x * waveform.Length / width)];
        }

        var peak = 0f;
        for (var x = 0; x < width; x++)
        {
            var sum = 0f;
            var count = 0;
            for (var k = Math.Max(0, x - SmoothingRadius); k <= Math.Min(width - 1, x + SmoothingRadius); k++)
            {
                sum += _wave[k];
                count++;
            }

            _smoothed[x] = sum / count;
            peak = Math.Max(peak, MathF.Abs(_smoothed[x]));
        }

        _wavePeak = Math.Max(Math.Max(peak, MinWavePeak), _wavePeak * MathF.Pow(WavePeakDecayPerFrame, frames));
        for (var x = 0; x < width; x++)
        {
            _smoothed[x] /= _wavePeak;
        }

        return _smoothed;
    }

    // Kolona po kolona: uspravna crta od prethodne tačke do ove (pa nema rupa), sa slabijim sjajem iznad i ispod.
    private void DrawHorizontal(ReadOnlySpan<float> waveform, float frames, float? center = null, float sign = 1)
    {
        var wave = PrepareWave(waveform, frames);
        var baseline = (Height - 1) * (center ?? Preset.WaveCenter);
        var scale = Height * Preset.WaveHeight * sign * (center is null ? 1 : 0.6f);
        var previous = -1;

        for (var x = 0; x < Width; x++)
        {
            var y = Math.Clamp((int)MathF.Round(baseline - (wave[x] * scale * _envelope[x])), 0, Height - 1);
            if (previous < 0)
            {
                previous = y;
            }

            var from = Math.Min(previous, y);
            var to = Math.Max(previous, y);
            for (var row = from; row <= to; row++)
            {
                Light(x, row, 1f);
            }

            Light(x, from - 1, GlowIntensity);
            Light(x, to + 1, GlowIntensity);
            previous = y;
        }
    }

    // Zatvoren krug čiji poluprečnik prati talas; ceo krug se polako okreće.
    private void DrawCircle(ReadOnlySpan<float> waveform, float frames)
    {
        var wave = PrepareWave(waveform, frames);
        var centerX = (Width - 1) / 2f;
        var centerY = (Height - 1) / 2f;
        var radius = Math.Min(Width, Height) * RingRadius;
        var turn = (float)(_time * 0.3);
        var count = wave.Length;
        float previousX = 0, previousY = 0;

        for (var i = 0; i <= count; i++)
        {
            var sample = wave[i % count];
            var angle = (2 * MathF.PI * i / count) + turn;
            var r = radius * (1 + (sample * Preset.WaveHeight));
            var x = centerX + (MathF.Cos(angle) * r);
            var y = centerY + (MathF.Sin(angle) * r);
            if (i > 0)
            {
                DrawLine(previousX, previousY, x, y);
            }

            previousX = x;
            previousY = y;
        }
    }

    // Zraci iz kruga: levo i desno u ogledalu, niski tonovi gore.
    private void DrawSpectrumRing(ReadOnlySpan<float> spectrum)
    {
        if (spectrum.IsEmpty)
        {
            return;
        }

        var centerX = (Width - 1) / 2f;
        var centerY = (Height - 1) / 2f;
        var size = Math.Min(Width, Height);
        var inner = size * RingRadius;
        var count = spectrum.Length;

        for (var i = 0; i < count; i++)
        {
            var length = size * RayLength * Math.Clamp(spectrum[i], 0f, 1f);
            var offset = MathF.PI * (i + 0.5f) / count;
            foreach (var angle in (ReadOnlySpan<float>)[-MathF.PI / 2 + offset, -MathF.PI / 2 - offset])
            {
                var cos = MathF.Cos(angle);
                var sin = MathF.Sin(angle);
                DrawLine(centerX + (cos * inner), centerY + (sin * inner), centerX + (cos * (inner + length)), centerY + (sin * (inner + length)));
            }
        }
    }

    // Tačka (talas, talas malo kasnije): krivulja oko sredine koja menja oblik sa tonom.
    private void DrawLissajous(ReadOnlySpan<float> waveform, float frames)
    {
        var wave = PrepareWave(waveform, frames);
        var centerX = (Width - 1) / 2f;
        var centerY = (Height - 1) / 2f;
        var scale = Math.Min(Width, Height) * Preset.WaveHeight;
        var delay = Math.Max(1, (int)(wave.Length * LissajousDelay));
        float previousX = 0, previousY = 0;

        for (var i = 0; i + delay < wave.Length; i++)
        {
            var x = centerX + (wave[i] * scale);
            var y = centerY - (wave[i + delay] * scale);
            if (i > 0)
            {
                DrawLine(previousX, previousY, x, y);
            }

            previousX = x;
            previousY = y;
        }
    }

    // Stubići pri dnu: svetao vrh i nešto slabija unutrašnjost; tok ih diže kao plamen.
    private void DrawSpectrumBars(ReadOnlySpan<float> spectrum)
    {
        if (spectrum.IsEmpty)
        {
            return;
        }

        var count = spectrum.Length;
        var bottom = Height - 1;
        for (var x = 0; x < Width; x++)
        {
            var band = Math.Min(count - 1, x * count / Width);
            var top = bottom - (int)(Math.Clamp(spectrum[band], 0f, 1f) * Height * BarHeight);
            if (top >= bottom)
            {
                continue;
            }

            for (var y = top + 1; y <= bottom; y++)
            {
                Light(x, y, BarFill);
            }

            Light(x, top, 1f);
        }
    }

    // Red po red: vodoravna crta od prethodne tačke do ove; obvojnica je ista kao kod vodoravnog talasa, po visini.
    private void DrawVertical(ReadOnlySpan<float> waveform, float frames)
    {
        var wave = PrepareWave(waveform, frames);
        var centerX = (Width - 1) / 2f;
        var scale = Width * Preset.WaveHeight * 0.6f;
        var previous = -1;

        for (var y = 0; y < Height; y++)
        {
            var sample = wave[(int)((long)y * wave.Length / Height)];
            var envelope = EnvelopeFloor + ((1 - EnvelopeFloor) * MathF.Abs(MathF.Sin(2 * MathF.PI * y / (Height - 1))));
            var x = Math.Clamp((int)MathF.Round(centerX + (sample * scale * envelope)), 0, Width - 1);
            if (previous < 0)
            {
                previous = x;
            }

            var from = Math.Min(previous, x);
            var to = Math.Max(previous, x);
            for (var column = from; column <= to; column++)
            {
                Light(column, y, 1f);
            }

            Light(from - 1, y, GlowIntensity);
            Light(to + 1, y, GlowIntensity);
            previous = x;
        }
    }

    // Spirala od sredine ka ivici (tri okreta) čiji se poluprečnik pomera sa talasom; cela se polako vrti.
    private void DrawSpiral(ReadOnlySpan<float> waveform, float frames)
    {
        var wave = PrepareWave(waveform, frames);
        var centerX = (Width - 1) / 2f;
        var centerY = (Height - 1) / 2f;
        var maxRadius = Math.Min(Width, Height) * 0.45f;
        var turn = (float)(_time * 0.5);
        var count = wave.Length;
        float previousX = centerX, previousY = centerY;

        for (var i = 0; i < count; i++)
        {
            var t = (float)i / count;
            var angle = (t * SpiralTurns * 2 * MathF.PI) + turn;
            var r = maxRadius * t * (1 + (wave[i] * Preset.WaveHeight * 0.5f));
            var x = centerX + (MathF.Cos(angle) * r);
            var y = centerY + (MathF.Sin(angle) * r);
            if (i > 0)
            {
                DrawLine(previousX, previousY, x, y);
            }

            previousX = x;
            previousY = y;
        }
    }

    // Varnice: broj prati jačinu zvuka (bas i ceo spektar), mesta su nasumična, a tok ih razvlači u tragove.
    private void DrawSparks(ReadOnlySpan<float> spectrum, float bass, float frames)
    {
        var energy = 0f;
        foreach (var level in spectrum)
        {
            energy += level;
        }

        energy = spectrum.IsEmpty ? 0 : energy / spectrum.Length;
        var count = (int)(((bass * MaxBassSparks) + (energy * MaxSpectrumSparks)) * Math.Max(frames, 0.5f));
        for (var i = 0; i < count; i++)
        {
            // Mala zvezda: puna sredina, sjaj koji slabi ka ivici.
            var x = _random.Next(Width);
            var y = _random.Next(Height);
            for (var dy = -SparkRadius; dy <= SparkRadius; dy++)
            {
                for (var dx = -SparkRadius; dx <= SparkRadius; dx++)
                {
                    var distance = Math.Abs(dx) + Math.Abs(dy);
                    if (distance <= SparkRadius)
                    {
                        Light(x + dx, y + dy, distance == 0 ? 1f : GlowIntensity / distance);
                    }
                }
            }
        }
    }

    /// <summary>Prava linija sa sjajem oko nje (DDA: tačka na svaki piksel duže ose); i u ogledalu, po simetriji.</summary>
    public void DrawLine(float x0, float y0, float x1, float y1)
    {
        var steps = (int)MathF.Ceiling(Math.Max(MathF.Abs(x1 - x0), MathF.Abs(y1 - y0)));
        steps = Math.Max(steps, 1);
        for (var s = 0; s <= steps; s++)
        {
            var t = (float)s / steps;
            var x = (int)MathF.Round(x0 + ((x1 - x0) * t));
            var y = (int)MathF.Round(y0 + ((y1 - y0) * t));
            Light(x, y, 1f);
            Light(x - 1, y, GlowIntensity);
            Light(x + 1, y, GlowIntensity);
            Light(x, y - 1, GlowIntensity);
            Light(x, y + 1, GlowIntensity);
        }
    }

    /// <summary>Tačka jačine 0–1 (jača ostaje), i njene slike u ogledalu kad vizualizator ima simetriju.</summary>
    public void Light(int x, int y, float intensity)
    {
        Plot(x, y, intensity);
        switch (Preset.Symmetry)
        {
            case VisualizerSymmetry.MirrorLeftRight:
                Plot(Width - 1 - x, y, intensity);
                break;
            case VisualizerSymmetry.MirrorTopBottom:
                Plot(x, Height - 1 - y, intensity);
                break;
            case VisualizerSymmetry.Quad:
                Plot(Width - 1 - x, y, intensity);
                Plot(x, Height - 1 - y, intensity);
                Plot(Width - 1 - x, Height - 1 - y, intensity);
                break;
        }
    }

    private void Plot(int x, int y, float intensity)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return;
        }

        ref var pixel = ref _current[(y * Width) + x];
        pixel = Math.Max(pixel, intensity);
    }
}
