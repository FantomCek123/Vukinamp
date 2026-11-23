namespace VukinamP.Audio.Dsp;

/// <summary>Pretvaranje decibela u linearno pojačanje (amplitudu) i nazad.</summary>
public static class Decibels
{
    /// <summary>Linearno pojačanje za dato pojačanje u dB (0 dB = 1, −6 dB ≈ 0,5).</summary>
    public static float ToGain(double decibels) => (float)Math.Pow(10, decibels / 20);

    /// <summary>Pojačanje u dB za datu linearnu vrednost; za nulu je −∞.</summary>
    public static double FromGain(double gain) => 20 * Math.Log10(gain);
}
