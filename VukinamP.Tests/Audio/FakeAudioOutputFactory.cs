using NAudio.Wave;
using VukinamP.Audio.Output;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Pravi lažne izlaze i po potrebi "nema uređaja"; test sam šalje obaveštenja o promeni uređaja. Određeni uređaji
/// postoje dok su u <see cref="AvailableDevices"/>; podrazumevani postoji dok je <see cref="HasDevice"/>.
/// </summary>
internal sealed class FakeAudioOutputFactory : IAudioOutputFactory
{
    public event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    public int SampleRate { get; set; } = 48_000;

    /// <summary>Frekvencije određenih uređaja (ostali imaju <see cref="SampleRate"/>).</summary>
    public Dictionary<string, int> DeviceSampleRates { get; } = [];

    public bool HasDevice { get; set; } = true;

    public TimeSpan OutputLatency { get; set; }

    /// <summary>Određeni uređaji koji su sada priključeni.</summary>
    public HashSet<string> AvailableDevices { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Ako postoji, sledeći napravljeni izlaz baca ovaj izuzetak iz <c>Init</c>.</summary>
    public Exception? NextInitException { get; set; }

    public List<FakeWavePlayer> Created { get; } = [];

    /// <summary>Uređaj za svaki napravljen izlaz (null je podrazumevani), istim redom kao <see cref="Created"/>.</summary>
    public List<string?> CreatedDevices { get; } = [];

    public FakeWavePlayer Current => Created[^1];

    public string? CurrentDevice => CreatedDevices[^1];

    public int? GetDeviceSampleRate(string? deviceId)
    {
        if (deviceId is not null && AvailableDevices.Contains(deviceId))
        {
            return DeviceSampleRates.TryGetValue(deviceId, out var rate) ? rate : SampleRate;
        }

        return HasDevice ? SampleRate : null;
    }

    public bool IsDeviceAvailable(string deviceId) => AvailableDevices.Contains(deviceId);

    public IWavePlayer Create(string? deviceId)
    {
        if (deviceId is null ? !HasDevice : !AvailableDevices.Contains(deviceId))
        {
            throw new AudioOutputException("Nema uređaja.");
        }

        var output = new FakeWavePlayer { InitException = NextInitException };
        NextInitException = null;
        Created.Add(output);
        CreatedDevices.Add(deviceId);
        return output;
    }

    public void RaiseDeviceChanged(AudioDeviceChangeKind kind) =>
        DeviceChanged?.Invoke(this, new AudioDeviceChangedEventArgs(kind));
}
