using NAudio.Wave;
using VuknamP.Audio.Output;

namespace VuknamP.Tests.Audio;

/// <summary>Pravi lažne izlaze i po potrebi "nema uređaja"; test sam šalje obaveštenja o promeni uređaja.</summary>
internal sealed class FakeAudioOutputFactory : IAudioOutputFactory
{
    public event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    public int SampleRate { get; set; } = 48_000;

    public bool HasDevice { get; set; } = true;

    /// <summary>Ako postoji, sledeći napravljeni izlaz baca ovaj izuzetak iz <c>Init</c>.</summary>
    public Exception? NextInitException { get; set; }

    public List<FakeWavePlayer> Created { get; } = [];

    public FakeWavePlayer Current => Created[^1];

    public int? GetDeviceSampleRate() => HasDevice ? SampleRate : null;

    public IWavePlayer Create()
    {
        if (!HasDevice)
        {
            throw new AudioOutputException("Nema uređaja.");
        }

        var output = new FakeWavePlayer { InitException = NextInitException };
        NextInitException = null;
        Created.Add(output);
        return output;
    }

    public void RaiseDeviceChanged(AudioDeviceChangeKind kind) =>
        DeviceChanged?.Invoke(this, new AudioDeviceChangedEventArgs(kind));
}
