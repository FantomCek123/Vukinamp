using NAudio.Wave;

namespace VuknamP.Audio.Output;

/// <summary>Pravi audio izlaz na trenutnom uređaju i javlja promene uređaja (u testovima lažni izlaz).</summary>
public interface IAudioOutputFactory
{
    /// <summary>
    /// Promena uređaja. Stiže sa niti Windows audio servisa: slušalac ne sme da radi ništa dugo ni da otvara izlaz
    /// na toj niti, nego samo zakaže posao.
    /// </summary>
    event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    /// <summary>Frekvencija kojom uređaj miksuje zvuk; <see langword="null"/> ako uređaja nema.</summary>
    int? GetDeviceSampleRate();

    /// <summary>Pravi izlaz na trenutnom uređaju (još bez <c>Init</c>).</summary>
    /// <exception cref="AudioOutputException">Nema izlaznog uređaja.</exception>
    IWavePlayer Create();
}
