namespace VuknamP.UI.Visualization;

/// <summary>
/// Vizualizacija "plamen od talasa" za prozor "Visualization" (zahtev korisnika: kao vizualizacija u Winampu, slika
/// G-Force prozora): talasni oblik zvuka se crta kao belo-žuta munja, a prethodne sličice se pomeraju od sredine uz
/// vrtloge i tamne, pa tragovi prelaze u narandžasti, ljubičasti i plavi dim i nestaju.
/// </summary>
/// <remarks>
/// <para>
/// Sve se računa u maloj slici jačine (0–1 po pikselu), koja se na kraju boji paletom (<see cref="FlamePalette"/>) i
/// rasteže na prozor. Postupak je klasična "povratna sprega" (feedback): nova sličica = stara, uzorkovana sa malo
/// pomerenog mesta (bilinearno) i pomnožena sa slabljenjem, plus nov talas.
/// </para>
/// <para>
/// Pomeranje: vertikalno od središnje linije (dim se diže i spušta), malo horizontalno ka ivicama, i vrtlozi od
/// sinusa koji zavise samo od reda ili samo od kolone (tablice po sličici, pa je cena po pikselu mala). Bas pojača
/// pomeranje i vrtloge. Talas se crta po obvojnici sa dva "krila" (najširi na četvrtinama, uzak na sredini i ivicama),
/// a jačina se sama prilagođava pesmi (prati nedavni vrh talasa). Redovi se računaju paralelno (više jezgara).
/// </para>
/// </remarks>
public sealed class FlameVisualizer
{
    /// <summary>Koliko slike ostane posle jedne sličice od 1/30 s (ostatak tamni).</summary>
    public const float DecayPerFrame = 0.94f;

    private const double ReferenceFrameSeconds = 1.0 / 30;
    private const double MaxStepSeconds = 0.1;

    // Pomeranje po sličici od 1/30 s, kao deo udaljenosti od sredine.
    private const float BaseVerticalZoom = 0.009f;
    private const float BassVerticalZoom = 0.025f;
    private const float HorizontalZoom = 0.004f;

    // Vrtlozi, u pikselima unutrašnje slike po sličici od 1/30 s.
    private const float BaseTurbulence = 0.7f;
    private const float BassTurbulence = 1.6f;

    // Talas: najveći otklon kao deo visine, najmanja obvojnica i praćenje vrha.
    private const float WaveHeight = 0.36f;
    private const float EnvelopeFloor = 0.15f;
    private const float MinWavePeak = 0.08f;
    private const float WavePeakDecayPerFrame = 0.97f;
    private const float GlowIntensity = 0.55f;

    // Talas se pegla pokretnim prosekom (kolona ± ovoliko), pa munja ima glatke krivine umesto sitnog šuma.
    private const int SmoothingRadius = 2;

    private float[] _current = [];
    private float[] _next = [];
    private float[] _rowShift = [];
    private float[] _columnShift = [];
    private float[] _envelope = [];
    private float[] _wave = [];
    private float[] _smoothed = [];
    private double _time;
    private float _wavePeak = MinWavePeak;

    public FlameVisualizer(int width, int height) => Resize(width, height);

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Jačina piksela (0–1), red po red; za testove i boju.</summary>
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

    /// <summary>
    /// Jedna sličica posle <paramref name="elapsed"/>. <paramref name="waveform"/> je talasni oblik (−1–1) raspoređen
    /// preko cele širine, ili prazan kad se ništa ne čuje (tada dim samo nestaje); <paramref name="bass"/> je jačina
    /// niskih tonova (0–1).
    /// </summary>
    public void Step(ReadOnlySpan<float> waveform, float bass, TimeSpan elapsed)
    {
        var seconds = Math.Clamp(elapsed.TotalSeconds, 0, MaxStepSeconds);
        var frames = (float)(seconds / ReferenceFrameSeconds);
        _time += seconds;
        bass = Math.Clamp(bass, 0f, 1f);

        Flow(frames, bass);
        (_current, _next) = (_next, _current);

        if (!waveform.IsEmpty)
        {
            DrawWave(waveform, frames);
        }
    }

    /// <summary>Boji sliku paletom u piksele (ARGB, red po red).</summary>
    public void Render(Span<int> pixels)
    {
        if (pixels.Length < _current.Length)
        {
            throw new ArgumentException("Premalo mesta za piksele.", nameof(pixels));
        }

        for (var i = 0; i < _current.Length; i++)
        {
            pixels[i] = FlamePalette.Get(_current[i]);
        }
    }

    // Nova slika uzorkuje staru sa mesta bližeg sredini (pa se sadržaj širi od nje), uz vrtloge i slabljenje.
    private void Flow(float frames, float bass)
    {
        var width = Width;
        var height = Height;
        var centerX = (width - 1) / 2f;
        var centerY = (height - 1) / 2f;
        var zoomY = 1 - ((BaseVerticalZoom + (BassVerticalZoom * bass)) * frames);
        var zoomX = 1 - (HorizontalZoom * frames);
        var decay = MathF.Pow(DecayPerFrame, frames);
        var turbulence = (BaseTurbulence + (BassTurbulence * bass)) * frames;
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
            var fromY = centerY + ((y - centerY) * zoomY);
            for (var x = 0; x < width; x++)
            {
                var sx = centerX + ((x - centerX) * zoomX) + _rowShift[y];
                var sy = fromY + _columnShift[x];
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

    // Kolona po kolona: uspravna crta od prethodne tačke do ove (pa nema rupa), sa slabijim sjajem iznad i ispod.
    private void DrawWave(ReadOnlySpan<float> waveform, float frames)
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

        var height = Height;
        var centerY = (height - 1) / 2f;
        var scale = height * WaveHeight / _wavePeak;
        var previous = -1;

        for (var x = 0; x < width; x++)
        {
            var y = (int)MathF.Round(centerY - (_smoothed[x] * scale * _envelope[x]));
            y = Math.Clamp(y, 0, height - 1);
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

    private void Light(int x, int y, float intensity)
    {
        if (y < 0 || y >= Height)
        {
            return;
        }

        ref var pixel = ref _current[(y * Width) + x];
        pixel = Math.Max(pixel, intensity);
    }
}
