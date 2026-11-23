using NAudio.Wave;

namespace VukinamP.Audio.Formats;

/// <summary>
/// Zajednički format u kome deck-ovi daju zvuk i u kome radi mikser: IEEE float, stereo.
/// Frekvenciju bira engine (frekvencija izlaznog uređaja), pa je ona parametar, a ne konstanta.
/// </summary>
public static class MixFormat
{
    public const int Channels = 2;

    /// <summary>Frekvencija kad engine nema bolji podatak (najčešća frekvencija Windows uređaja).</summary>
    public const int DefaultSampleRate = 48_000;

    public const int MinSampleRate = 8_000;
    public const int MaxSampleRate = 384_000;

    /// <summary>Format sa zadatom frekvencijom.</summary>
    public static WaveFormat Create(int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, MinSampleRate);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sampleRate, MaxSampleRate);

        return WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, Channels);
    }

    /// <summary>Da li je format zajednički (float, stereo, frekvencija u dozvoljenom opsegu).</summary>
    public static bool IsMixFormat(WaveFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);

        return format.Encoding == WaveFormatEncoding.IeeeFloat
            && format.BitsPerSample == sizeof(float) * 8
            && format.Channels == Channels
            && format.SampleRate is >= MinSampleRate and <= MaxSampleRate;
    }
}
