using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace VuknamP.Audio.Output;

/// <summary>
/// Pravi WASAPI izlaz na podrazumevanom Windows uređaju za multimediju i javlja promene uređaja
/// (izbor određenog uređaja dolazi u koraku 28).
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

    public int? GetDeviceSampleRate()
    {
        try
        {
            using var device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, DeviceRole);
            using var client = device.AudioClient;
            return client.MixFormat.SampleRate;
        }
        catch (COMException)
        {
            return null;
        }
    }

    /// <summary>
    /// Deljeni režim (ostali programi i dalje sviraju), sa event sinhronizacijom.
    /// Ako uređaj miksuje u drugoj frekvenciji od izvora, WASAPI sam konvertuje.
    /// </summary>
    public IWavePlayer Create()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        MMDevice device;
        try
        {
            device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, DeviceRole);
        }
        catch (COMException exception)
        {
            throw new AudioOutputException("Nema izlaznog audio uređaja.", exception);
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
}
