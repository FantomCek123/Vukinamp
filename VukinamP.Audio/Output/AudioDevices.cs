using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace VukinamP.Audio.Output;

/// <summary>Izlazni audio uređaji Windowsa (za izbor uređaja u podešavanjima).</summary>
public static class AudioDevices
{
    /// <summary>Uređaji koji su sada uključeni i priključeni, po nazivu. Prazno kad Windows audio ne radi.</summary>
    public static IReadOnlyList<AudioDeviceInfo> GetOutputDevices()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            var devices = new List<AudioDeviceInfo>();
            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                using (device)
                {
                    devices.Add(new AudioDeviceInfo(device.ID, device.FriendlyName));
                }
            }

            return [.. devices.OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)];
        }
        catch (COMException)
        {
            return [];
        }
    }

    /// <summary>Naziv uređaja i kad nije priključen (Windows pamti poznate uređaje); null kad ga Windows ne zna.</summary>
    public static string? TryGetName(string deviceId)
    {
        ArgumentNullException.ThrowIfNull(deviceId);

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDevice(deviceId);
            return device.FriendlyName;
        }
        catch (Exception exception) when (exception is COMException or ArgumentException)
        {
            return null;
        }
    }
}
