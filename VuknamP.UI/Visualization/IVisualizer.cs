namespace VuknamP.UI.Visualization;

/// <summary>
/// Jedan vizualizator prozora "Visualization": iz zvuka pravi sliku u unutrašnjoj veličini, sličicu po sličicu.
/// Vrste: <see cref="FeedbackVisualizer"/> (oblik koji ostavlja trag: talasi, 3D žice, zvezde, drveće, IFS fraktali) i
/// <see cref="FieldVisualizer"/> (slika koja se računa za svaki piksel: Julia i Mandelbrot fraktali, plazma, tunel...).
/// </summary>
public interface IVisualizer
{
    int Width { get; }

    int Height { get; }

    /// <summary>Nova veličina unutrašnje slike; slika se briše.</summary>
    void Resize(int width, int height);

    /// <summary>
    /// Jedna sličica posle <paramref name="elapsed"/>. <paramref name="waveform"/> (−1–1) je prazan kad se ništa ne
    /// čuje; <paramref name="spectrum"/> su opsezi 0–1 od niskih ka visokim; <paramref name="bass"/> je 0–1.
    /// </summary>
    void Step(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, TimeSpan elapsed);

    /// <summary>Boji sliku u piksele (ARGB, red po red).</summary>
    void Render(Span<int> pixels);
}
