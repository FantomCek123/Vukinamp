using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace VuknamP.Audio.Output;

/// <summary>Pravi WASAPI izlaz na podrazumevanom Windows uređaju (izbor uređaja dolazi u koraku 28).</summary>
public static class WasapiOutputFactory
{
    /// <summary>
    /// Kašnjenje izlaza. Manje znači brži odziv na Pause/Stop, veće je otpornije na zastoje na slabim mašinama.
    /// </summary>
    public const int DefaultLatencyMilliseconds = 100;

    /// <summary>
    /// Deljeni režim (ostali programi i dalje sviraju), sa event sinhronizacijom.
    /// Ako uređaj ne prihvata format izvora, WASAPI ga sam konvertuje.
    /// </summary>
    public static IWavePlayer CreateDefault() =>
        new WasapiOut(AudioClientShareMode.Shared, useEventSync: true, DefaultLatencyMilliseconds);
}
