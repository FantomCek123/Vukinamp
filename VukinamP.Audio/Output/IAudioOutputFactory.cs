using NAudio.Wave;

namespace VukinamP.Audio.Output;

/// <summary>Pravi audio izlaz na zadatom ili podrazumevanom uređaju i javlja promene uređaja (u testovima lažni izlaz).</summary>
public interface IAudioOutputFactory
{
    /// <summary>
    /// Promena uređaja. Stiže sa niti Windows audio servisa: slušalac ne sme da radi ništa dugo ni da otvara izlaz
    /// na toj niti, nego samo zakaže posao.
    /// </summary>
    event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    /// <summary>
    /// Frekvencija kojom uređaj <paramref name="deviceId"/> miksuje zvuk (null ili nedostupan: podrazumevani uređaj);
    /// <see langword="null"/> ako uređaja nema.
    /// </summary>
    int? GetDeviceSampleRate(string? deviceId);

    /// <summary>Da li je uređaj <paramref name="deviceId"/> sada uključen i priključen.</summary>
    bool IsDeviceAvailable(string deviceId);

    /// <summary>Koliko izlaz drži zvuk u baferu pre nego što se čuje (WASAPI kašnjenje); za usklađivanje slike videa.</summary>
    TimeSpan OutputLatency => TimeSpan.Zero;

    /// <summary>Pravi izlaz (još bez <c>Init</c>) na uređaju <paramref name="deviceId"/>, a za null na podrazumevanom.</summary>
    /// <exception cref="AudioOutputException">Uređaj nije dostupan, odnosno nema nijednog izlaznog uređaja.</exception>
    IWavePlayer Create(string? deviceId);
}
