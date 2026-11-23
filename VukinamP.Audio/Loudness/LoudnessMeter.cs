using VukinamP.Core.Loudness;

namespace VukinamP.Audio.Loudness;

/// <summary>
/// Merač integrisane glasnoće po ITU-R BS.1770-4 (EBU R 128): K-filter, blokovi od 400 ms koji se preklapaju 75 %,
/// apsolutni prag <see cref="AbsoluteGate"/> i relativni prag <see cref="RelativeGate"/>. Meri i najveći uzorak.
/// </summary>
/// <remarks>
/// <para>
/// Svi kanali imaju težinu 1, kao levi, desni i centralni u standardu. Meri se stereo zvuk kakav se pušta
/// (višekanalni je već miksovan u stereo), pa težine surround kanala nisu potrebne.
/// </para>
/// <para>
/// Relativni prag zavisi od cele pesme, pa merač čuva energiju svakog bloka iznad apsolutnog praga: 8 bajtova na
/// 100 ms zvuka, oko 290 KB za sat. Nepotpun blok na kraju se ne računa, kao u standardu.
/// </para>
/// <para>
/// Vrh je najveća apsolutna vrednost uzorka (sample peak), ne true peak: vrhove između uzoraka hvata limiter na kraju
/// lanca. Nije thread-safe.
/// </para>
/// </remarks>
public sealed class LoudnessMeter
{
    /// <summary>Blokovi tiši od ovoga (LUFS) se ne računaju: tišina ne spušta glasnoću pesme.</summary>
    public const double AbsoluteGate = -70;

    /// <summary>Blokovi tiši od ovoliko LU ispod proseka se ne računaju: tihi delovi ne spuštaju glasnoću pesme.</summary>
    public const double RelativeGate = -10;

    // Iz standarda: sinus od 1 kHz punog opsega u jednom kanalu daje −3,01 LUFS (poništava pojačanje K-filtera na 1 kHz).
    private const double LoudnessOffset = -0.691;

    // Blok od 400 ms su četiri koraka od 100 ms: svakih 100 ms završi se jedan blok (preklapanje 75 %).
    private const int StepsPerBlock = 4;
    private const int StepsPerSecond = 10;

    private readonly KWeightingFilter _filter;
    private readonly int _stepFrames;
    private readonly double[] _stepEnergies = new double[StepsPerBlock];
    private readonly List<double> _blockEnergies = [];

    private long _completedSteps;
    private int _framesInStep;
    private double _stepEnergy;
    private double _peak;

    /// <param name="sampleRate">Frekvencija signala (najmanje <see cref="KWeightingFilter.MinSampleRate"/>).</param>
    /// <param name="channels">Broj kanala; uzorci stižu naizmenično po kanalima.</param>
    public LoudnessMeter(int sampleRate, int channels)
    {
        _filter = new KWeightingFilter(sampleRate, channels);
        _stepFrames = (int)Math.Round((double)sampleRate / StepsPerSecond, MidpointRounding.AwayFromZero);
    }

    public int SampleRate => _filter.SampleRate;

    public int Channels => _filter.Channels;

    /// <summary>Koliko okvira je izmereno.</summary>
    public long FramesProcessed { get; private set; }

    /// <summary>Koliko je potpunih blokova od 400 ms izmereno (svi, i oni ispod praga).</summary>
    public long BlockCount => Math.Max(0, _completedSteps - StepsPerBlock + 1);

    /// <summary>Najveća apsolutna vrednost uzorka do sada (1 = 0 dBFS).</summary>
    public double SamplePeak => _peak;

    /// <summary>
    /// Integrisana glasnoća do sada, u LUFS; <see langword="null"/> kad nema nijednog bloka iznad apsolutnog praga
    /// (tišina, ili manje od 400 ms zvuka).
    /// </summary>
    public double? IntegratedLoudness
    {
        get
        {
            if (_blockEnergies.Count == 0)
            {
                return null;
            }

            var relativeGate = ToLoudness(_blockEnergies.Average()) + RelativeGate;
            var sum = 0.0;
            var count = 0;

            foreach (var energy in _blockEnergies)
            {
                if (ToLoudness(energy) > relativeGate)
                {
                    sum += energy;
                    count++;
                }
            }

            // Najglasniji blok je uvek iznad proseka, pa makar jedan prolazi.
            return ToLoudness(sum / count);
        }
    }

    /// <summary>Dodaje uzorke; kanali idu naizmenično, a broj uzoraka mora biti ceo broj okvira.</summary>
    public void Process(ReadOnlySpan<float> samples)
    {
        var channels = _filter.Channels;
        if (samples.Length % channels != 0)
        {
            throw new ArgumentException("Broj uzoraka mora biti ceo broj okvira.", nameof(samples));
        }

        var index = 0;
        while (index < samples.Length)
        {
            for (var channel = 0; channel < channels; channel++, index++)
            {
                var sample = samples[index];

                // Neispravan uzorak bi zauvek pokvario stanje filtera; računa se kao tišina.
                if (!float.IsFinite(sample))
                {
                    sample = 0f;
                }

                var magnitude = Math.Abs(sample);
                if (magnitude > _peak)
                {
                    _peak = magnitude;
                }

                var weighted = _filter.Process(channel, sample);
                _stepEnergy += weighted * weighted;
            }

            if (++_framesInStep == _stepFrames)
            {
                CompleteStep();
            }
        }

        FramesProcessed += samples.Length / channels;
    }

    /// <summary>Rezultat merenja do sada.</summary>
    public TrackLoudness GetResult() => new(IntegratedLoudness, SamplePeak);

    private static double ToLoudness(double energy) => LoudnessOffset + (10 * Math.Log10(energy));

    private void CompleteStep()
    {
        _stepEnergies[_completedSteps % StepsPerBlock] = _stepEnergy;
        _completedSteps++;
        _stepEnergy = 0;
        _framesInStep = 0;

        if (_completedSteps < StepsPerBlock)
        {
            return;
        }

        // Zbir srednjih kvadrata kanala (svi sa težinom 1) za poslednja četiri koraka.
        var sum = 0.0;
        foreach (var energy in _stepEnergies)
        {
            sum += energy;
        }

        var blockEnergy = sum / ((double)_stepFrames * StepsPerBlock);
        if (ToLoudness(blockEnergy) > AbsoluteGate)
        {
            _blockEnergies.Add(blockEnergy);
        }
    }
}
