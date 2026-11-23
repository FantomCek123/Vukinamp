using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace VukinamP.Audio.Output;

/// <summary>
/// Pravi WASAPI izlaz na izabranom uređaju ili na podrazumevanom Windows uređaju za multimediju i javlja promene
/// uređaja.
/// </summary>
public sealed class WasapiOutputFactory : IAudioOutputFactory, IDisposable
{
    /// <summary>
    /// Kašnjenje izlaza. Manje znači brži odziv, veće je otpornije na zastoje na slabim mašinama.
    /// </summary>
    public const int DefaultLatencyMilliseconds = 100;

    /// <summary>Uloga uređaja koju plejer prati (Windows "podrazumevani uređaj" za muziku i video).</summary>
    internal const Role DeviceRole = Role.Multimedia;

    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly DeviceNotificationClient _notificationClient;
    private bool _isDisposed;

    public WasapiOutputFactory()
    {
        _notificationClient = new DeviceNotificationClient(kind => DeviceChanged?.Invoke(this, new AudioDeviceChangedEventArgs(kind)));
        _enumerator.RegisterEndpointNotificationCallback(_notificationClient);
    }

    public event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    /// <summary>
    /// U deljenom režimu sa event sinhronizacijom izlaz drži bafer od <see cref="DefaultLatencyMilliseconds"/> skoro pun,
    /// pa pročitan zvuk otprilike toliko kasni dok se ne čuje. Kašnjenje samog uređaja (npr. Bluetooth slušalice) Windows
    /// ne javlja pouzdano; za njega služi kašnjenje zvuka u podešavanjima videa.
    /// </summary>
    public TimeSpan OutputLatency { get; } = TimeSpan.FromMilliseconds(DefaultLatencyMilliseconds);

    public int? GetDeviceSampleRate(string? deviceId)
    {
        var device = TryGetActiveDevice(deviceId) ?? TryGetDefaultDevice();
        if (device is null)
        {
            return null;
        }

        try
        {
            using (device)
            using (var client = device.AudioClient)
            {
                return client.MixFormat.SampleRate;
            }
        }
        catch (COMException)
        {
            return null;
        }
    }

    public bool IsDeviceAvailable(string deviceId)
    {
        ArgumentNullException.ThrowIfNull(deviceId);

        using var device = TryGetActiveDevice(deviceId);
        return device is not null;
    }

    /// <summary>
    /// Deljeni režim (ostali programi i dalje sviraju), sa event sinhronizacijom.
    /// Ako uređaj miksuje u drugoj frekvenciji od izvora, WASAPI sam konvertuje.
    /// </summary>
    public IWavePlayer Create(string? deviceId)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        var device = deviceId is null ? TryGetDefaultDevice() : TryGetActiveDevice(deviceId);
        if (device is null)
        {
            throw new AudioOutputException(deviceId is null ? "Nema izlaznog audio uređaja." : $"Audio uređaj '{deviceId}' nije dostupan.");
        }

        return new WasapiOut(device, AudioClientShareMode.Shared, useEventSync: true, DefaultLatencyMilliseconds);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _enumerator.UnregisterEndpointNotificationCallback(_notificationClient);
        _enumerator.Dispose();
    }

    private MMDevice? TryGetDefaultDevice()
    {
        try
        {
            return _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, DeviceRole);
        }
        catch (COMException)
        {
            return null;
        }
    }

    // Samo uključen i priključen izlazni uređaj; Windows pamti i izvučene, ali na njima izlaz ne može da se otvori.
    private MMDevice? TryGetActiveDevice(string? deviceId)
    {
        if (string.IsNullOrEmpty(deviceId))
        {
            return null;
        }

        MMDevice? device = null;
        try
        {
            device = _enumerator.GetDevice(deviceId);
            if (device.DataFlow == DataFlow.Render && device.State == DeviceState.Active)
            {
                return device;
            }
        }
        catch (Exception exception) when (exception is COMException or ArgumentException)
        {
            // Nepoznat Id (uređaj uklonjen iz Windowsa) se ponaša kao nepriključen uređaj.
        }

        device?.Dispose();
        return null;
    }
}
