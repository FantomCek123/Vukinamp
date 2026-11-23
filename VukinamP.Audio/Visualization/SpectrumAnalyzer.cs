using NAudio.Dsp;

namespace VukinamP.Audio.Visualization;

/// <summary>
/// Spektar za vizuelizaciju u stilu Winampa: FFT (NAudio) nad prozorom od <see cref="FftSize"/> uzoraka sa Hann
/// prozorom, pa grupisanje u opsege raspoređene logaritamski od <see cref="MinFrequency"/> do <see cref="MaxFrequency"/>.
/// Vrednost opsega je najjači bin u njemu, u decibelima, preslikan na 0–1 (<see cref="DynamicRangeDecibels"/> ispod
/// pune jačine je nula).
/// </summary>
/// <remarks>
/// Muzika ima manje energije u visokim tonovima, pa se viši opsezi podižu za <see cref="TiltDecibelsPerOctave"/> po
/// oktavi iznad najnižeg; tako stubići za običnu muziku izgledaju ujednačeno, kao u Winampu. Nije bezbedno sa više niti
/// odjednom (pozivalac zaključava). Posle konstruktora ne alocira.
/// </remarks>
public sealed class SpectrumAnalyzer
{
    /// <summary>Broj uzoraka koji se analizira odjednom (stepen dvojke; ~43 ms na 48 kHz).</summary>
    public const int FftSize = 2048;

    public const double MinFrequency = 40;

    public const double MaxFrequency = 16_000;

    /// <summary>
    /// Koliko decibela ispod pune jačine je dno displeja. Izmereno na muzici (YouTube keš): srednji nivo opsega je oko
    /// −21 dB, pa uz 40 dB stubić u proseku stoji na pola visine, a promene u pesmi ga pomeraju 1,5 puta više nego uz
    /// 60 dB (zahtev korisnika: niži stubići, a 50% više pomeranja).
    /// </summary>
    public const double DynamicRangeDecibels = 40;

    public const double TiltDecibelsPerOctave = 3;

    // NAudio FFT deli rezultat sa brojem uzoraka, a Hann prozor prepolovi amplitudu: sinus pune jačine daje 1/4 u svom binu.
    private const float AmplitudeScale = 4f;

    // Ispod ove amplitude je tišina (izbegava log od nule).
    private const double SilenceAmplitude = 1e-9;

    private static readonly int FftExponent = (int)Math.Log2(FftSize);

    private readonly float[] _window = new float[FftSize];
    private readonly Complex[] _fft = new Complex[FftSize];
    private readonly double _binWidth;
    private readonly double _maxFrequency;

    public SpectrumAnalyzer(int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 1);

        SampleRate = sampleRate;
        _binWidth = (double)sampleRate / FftSize;
        _maxFrequency = Math.Min(MaxFrequency, sampleRate / 2.0);

        for (var i = 0; i < FftSize; i++)
        {
            _window[i] = (float)FastFourierTransform.HannWindow(i, FftSize);
        }
    }

    public int SampleRate { get; }

    /// <summary>
    /// Računa spektar <paramref name="samples"/> (tačno <see cref="FftSize"/> mono uzoraka) u <paramref name="bands"/>
    /// opsega, od najnižeg ka najvišem; svaka vrednost je 0–1.
    /// </summary>
    public void Analyze(ReadOnlySpan<float> samples, Span<float> bands)
    {
        if (samples.Length != FftSize)
        {
            throw new ArgumentException($"Analizira se tačno {FftSize} uzoraka.", nameof(samples));
        }

        if (bands.IsEmpty)
        {
            return;
        }

        for (var i = 0; i < FftSize; i++)
        {
            _fft[i].X = samples[i] * _window[i];
            _fft[i].Y = 0f;
        }

        FastFourierTransform.FFT(forward: true, FftExponent, _fft);

        var lastBin = (FftSize / 2) - 1;
        var ratio = _maxFrequency / MinFrequency;
        for (var band = 0; band < bands.Length; band++)
        {
            var low = MinFrequency * Math.Pow(ratio, (double)band / bands.Length);
            var high = MinFrequency * Math.Pow(ratio, (double)(band + 1) / bands.Length);

            // Uzak opseg (niski tonovi) dobija bin u kome mu je sredina.
            var first = Math.Clamp((int)Math.Ceiling(low / _binWidth), 1, lastBin);
            var last = Math.Clamp((int)Math.Floor(high / _binWidth), 1, lastBin);
            if (last < first)
            {
                first = last = Math.Clamp((int)Math.Round(Math.Sqrt(low * high) / _binWidth), 1, lastBin);
            }

            var peak = 0f;
            for (var bin = first; bin <= last; bin++)
            {
                var magnitude = MathF.Sqrt((_fft[bin].X * _fft[bin].X) + (_fft[bin].Y * _fft[bin].Y));
                peak = Math.Max(peak, magnitude);
            }

            var amplitude = Math.Max(peak * AmplitudeScale, SilenceAmplitude);
            var octaves = Math.Log2(Math.Sqrt(low * high) / MinFrequency);
            var decibels = (20 * Math.Log10(amplitude)) + (octaves * TiltDecibelsPerOctave);
            bands[band] = (float)Math.Clamp(1 + (decibels / DynamicRangeDecibels), 0, 1);
        }
    }
}
