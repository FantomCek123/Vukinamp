using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace VukinamP.Audio.Output;

/// <summary>Prima obaveštenja Windowsa o audio uređajima i prosleđuje samo ona koja se tiču izlaza.</summary>
internal sealed class DeviceNotificationClient : IMMNotificationClient
{
    private readonly Action<AudioDeviceChangeKind> _onChange;

    public DeviceNotificationClient(Action<AudioDeviceChangeKind> onChange)
    {
        _onChange = onChange;
    }

    public void OnDeviceStateChanged(string deviceId, DeviceState newState) =>
        _onChange(AudioDeviceChangeKind.DeviceListChanged);

    public void OnDeviceAdded(string pwstrDeviceId) => _onChange(AudioDeviceChangeKind.DeviceListChanged);

    public void OnDeviceRemoved(string deviceId) => _onChange(AudioDeviceChangeKind.DeviceListChanged);

    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        // Windows javlja posebno za svaku ulogu; plejer prati ulogu za multimediju.
        if (flow == DataFlow.Render && role == WasapiOutputFactory.DeviceRole)
        {
            _onChange(AudioDeviceChangeKind.DefaultDeviceChanged);
        }
    }

    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key)
    {
    }
}
