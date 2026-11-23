namespace VukinamP.Audio.Loudness;

/// <summary>
/// K-filter iz ITU-R BS.1770: high-shelf od oko +4 dB iznad 1,7 kHz (uticaj glave), pa high-pass (RLB) ispod oko
/// 38 Hz. Svaki kanal ima svoje stanje.
/// </summary>
/// <remarks>
/// Standard daje koeficijente samo za 48 kHz. Ovde se računaju za svaku frekvenciju iz parametara analognih filtera
/// (isti postupak kao u biblioteci libebur128), pa na 48 kHz daju vrednosti iz standarda. Stanje je u
/// <see langword="double"/>, jer polovi RLB filtera leže tik uz jedinični krug. Nije thread-safe.
/// </remarks>
public sealed class KWeightingFilter
{
    /// <summary>Najniža frekvencija: shelf filter mora da bude ispod Nyquist-ove granice.</summary>
    public const int MinSampleRate = 4_000;

    // Parametri analognih prototipova, izvedeni iz koeficijenata standarda za 48 kHz.
    private const double ShelfFrequency = 1681.974450955533;
    private const double ShelfGainDecibels = 3.999843853973347;
    private const double ShelfQ = 0.7071752369554196;
    private const double ShelfBandGainExponent = 0.4996667741545416;
    private const double HighPassFrequency = 38.13547087602444;
    private const double HighPassQ = 0.5003270373238773;

    // Po kanalu: dva člana stanja shelf filtera, pa dva high-pass filtera.
    private const int StatePerChannel = 4;

    private readonly double[] _state;

    public KWeightingFilter(int sampleRate, int channels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, MinSampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);

        SampleRate = sampleRate;
        Channels = channels;
        Shelf = CreateShelf(sampleRate);
        HighPass = CreateHighPass(sampleRate);
        _state = new double[channels * StatePerChannel];
    }

    public int SampleRate { get; }

    public int Channels { get; }

    /// <summary>Prvi stepen: high-shelf.</summary>
    public BiquadCoefficients Shelf { get; }

    /// <summary>Drugi stepen: high-pass (RLB).</summary>
    public BiquadCoefficients HighPass { get; }

    /// <summary>Filtrira jedan uzorak zadatog kanala.</summary>
    public double Process(int channel, double sample)
    {
        var state = _state.AsSpan(channel * StatePerChannel, StatePerChannel);
        var shelved = Apply(Shelf, sample, ref state[0], ref state[1]);
        return Apply(HighPass, shelved, ref state[2], ref state[3]);
    }

    /// <summary>Briše stanje (nov signal kreće iz tišine).</summary>
    public void Reset() => Array.Clear(_state);

    // Transponovani direktni oblik II: dva člana stanja po stepenu, dobra numerička stabilnost.
    private static double Apply(in BiquadCoefficients c, double input, ref double z1, ref double z2)
    {
        var output = (c.B0 * input) + z1;
        z1 = (c.B1 * input) - (c.A1 * output) + z2;
        z2 = (c.B2 * input) - (c.A2 * output);
        return output;
    }

    private static BiquadCoefficients CreateShelf(int sampleRate)
    {
        var k = Math.Tan(Math.PI * ShelfFrequency / sampleRate);
        var highGain = Math.Pow(10, ShelfGainDecibels / 20);
        var bandGain = Math.Pow(highGain, ShelfBandGainExponent);
        var a0 = 1 + (k / ShelfQ) + (k * k);

        return new BiquadCoefficients(
            B0: (highGain + (bandGain * k / ShelfQ) + (k * k)) / a0,
            B1: 2 * ((k * k) - highGain) / a0,
            B2: (highGain - (bandGain * k / ShelfQ) + (k * k)) / a0,
            A1: 2 * ((k * k) - 1) / a0,
            A2: (1 - (k / ShelfQ) + (k * k)) / a0);
    }

    private static BiquadCoefficients CreateHighPass(int sampleRate)
    {
        var k = Math.Tan(Math.PI * HighPassFrequency / sampleRate);
        var a0 = 1 + (k / HighPassQ) + (k * k);

        // Brojilac ostaje 1, −2, 1 kao u standardu; pojačanje u propusnom opsegu je zato malo iznad 1, kao i tamo.
        return new BiquadCoefficients(
            B0: 1,
            B1: -2,
            B2: 1,
            A1: 2 * ((k * k) - 1) / a0,
            A2: (1 - (k / HighPassQ) + (k * k)) / a0);
    }
}
