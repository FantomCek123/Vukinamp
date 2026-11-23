using VukinamP.UI.Settings;

namespace VukinamP.UI.Visualization;

/// <summary>
/// Kretanje stubića spektra kao u Winampu: stubić odmah skoči na glasniji nivo, a pada ravnomerno
/// (<see cref="GetBarFalloff"/>); vrh iznad stubića ga gura nagore, a pada ubrzano, kao da ga vuče težina
/// (<see cref="GetPeakGravity"/>), pa kratko "lebdi" pre pada. Vrednosti su 0–1 (deo visine displeja).
/// </summary>
public sealed class SpectrumAnimator
{
    // Najduži korak koji se uzima odjednom: posle zastoja (prozor skriven) stubići ne preskaču ceo pad.
    private static readonly TimeSpan MaxStep = TimeSpan.FromMilliseconds(100);

    private readonly float[] _bars;
    private readonly float[] _peaks;
    private readonly float[] _peakSpeeds;

    public SpectrumAnimator(int bandCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bandCount, 1);

        _bars = new float[bandCount];
        _peaks = new float[bandCount];
        _peakSpeeds = new float[bandCount];
    }

    public int BandCount => _bars.Length;

    public ReadOnlySpan<float> Bars => _bars;

    public ReadOnlySpan<float> Peaks => _peaks;

    /// <summary>Svi stubići i vrhovi su pali do nule (nema više kretanja dok ne stigne zvuk).</summary>
    public bool IsSettled
    {
        get
        {
            for (var i = 0; i < _bars.Length; i++)
            {
                if (_bars[i] > 0 || _peaks[i] > 0)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Koliko visine displeja stubić padne u sekundi. Brzine prate opseg spektra (40 dB): stubić za sekundu padne isto
    /// decibela kao ranije uz 60 dB, pa prati pesmu, a pomera se 1,5 puta više.
    /// </summary>
    public static float GetBarFalloff(VisualizationFalloff falloff) => falloff switch
    {
        VisualizationFalloff.Slower => 1.2f,
        VisualizationFalloff.Slow => 2.1f,
        VisualizationFalloff.Fast => 5.4f,
        VisualizationFalloff.Faster => 8.1f,
        _ => 3.6f,
    };

    /// <summary>Ubrzanje pada vrha (visina displeja u sekundi na kvadrat).</summary>
    public static float GetPeakGravity(VisualizationFalloff falloff) => falloff switch
    {
        VisualizationFalloff.Slower => 0.6f,
        VisualizationFalloff.Slow => 1.2f,
        VisualizationFalloff.Fast => 5f,
        VisualizationFalloff.Faster => 10f,
        _ => 2.5f,
    };

    /// <summary>
    /// Pomera stubiće ka novim nivoima (<paramref name="levels"/>, isto koliko i opsega) posle <paramref name="elapsed"/>.
    /// </summary>
    public void Update(ReadOnlySpan<float> levels, TimeSpan elapsed, float barFalloff, float peakGravity)
    {
        if (levels.Length != _bars.Length)
        {
            throw new ArgumentException("Broj nivoa mora biti jednak broju opsega.", nameof(levels));
        }

        var seconds = (float)Math.Clamp(elapsed.TotalSeconds, 0, MaxStep.TotalSeconds);

        for (var i = 0; i < _bars.Length; i++)
        {
            var level = Math.Clamp(levels[i], 0f, 1f);
            var bar = Math.Max(level, _bars[i] - (barFalloff * seconds));
            _bars[i] = Math.Max(bar, 0f);

            if (_bars[i] >= _peaks[i])
            {
                _peaks[i] = _bars[i];
                _peakSpeeds[i] = 0f;
            }
            else
            {
                _peakSpeeds[i] += peakGravity * seconds;
                _peaks[i] = Math.Max(_bars[i], _peaks[i] - (_peakSpeeds[i] * seconds));
            }
        }
    }
}
