using Microsoft.Extensions.Time.Testing;
using NAudio.Wave;
using VukinamP.Audio.Output;

namespace VukinamP.Tests.Audio;

/// <summary>Izabrani izlazni uređaj: prelazak na podrazumevani kad nestane i povratak kad se vrati.</summary>
public sealed class AudioOutputDeviceSelectionTests : IDisposable
{
    private const string Headphones = "{0.0.0.00000000}.{headphones}";
    private const string Speakers = "{0.0.0.00000000}.{speakers}";

    private readonly FakeTimeProvider _time = new();
    private readonly FakeAudioOutputFactory _factory = new();
    private readonly IWaveProvider _source = new FloatWaveProvider(new ConstantSampleProvider(0.5f));
    private AudioOutputManager? _manager;

    public void Dispose() => _manager?.Dispose();

    [Fact]
    public void PreferredAvailable_OpensOnIt()
    {
        _factory.AvailableDevices.Add(Headphones);

        var manager = Create(Headphones);

        Assert.Equal(Headphones, _factory.CurrentDevice);
        Assert.False(manager.IsUsingFallbackDevice);
    }

    [Fact]
    public void NoPreference_OpensOnDefault()
    {
        var manager = Create(preferred: null);

        Assert.Null(_factory.CurrentDevice);
        Assert.Null(manager.PreferredDeviceId);
        Assert.False(manager.IsUsingFallbackDevice);
    }

    [Fact]
    public void PreferredMissingAtStart_UsesDefault()
    {
        var manager = Create(Headphones);

        Assert.Null(_factory.CurrentDevice);
        Assert.True(manager.IsUsingFallbackDevice);
        Assert.Equal(AudioOutputState.Stopped, manager.State);
    }

    [Fact]
    public void PreferredUnplugged_WhilePlaying_FallsBackToDefault_AndKeepsPlaying()
    {
        _factory.AvailableDevices.Add(Headphones);
        var manager = Create(Headphones);
        manager.Play();

        _factory.AvailableDevices.Remove(Headphones);
        _factory.Current.FailDevice();
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Null(_factory.CurrentDevice);
        Assert.True(manager.IsUsingFallbackDevice);
        Assert.Equal(AudioOutputState.Playing, manager.State);
    }

    [Fact]
    public void PreferredUnplugged_WhilePaused_FallsBackOnDeviceListChange()
    {
        _factory.AvailableDevices.Add(Headphones);
        var manager = Create(Headphones);
        manager.Play();
        manager.Pause();

        // Pauziran izlaz ne javlja da je uređaj nestao; javlja Windows promenom spiska uređaja.
        _factory.AvailableDevices.Remove(Headphones);
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DeviceListChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Null(_factory.CurrentDevice);
        Assert.True(manager.IsUsingFallbackDevice);
        Assert.Equal(0, _factory.Current.PlayCount);
    }

    [Fact]
    public void PreferredPluggedBackIn_ReturnsToIt_AndKeepsPlaying()
    {
        var manager = Create(Headphones);
        manager.Play();
        Assert.True(manager.IsUsingFallbackDevice);

        _factory.AvailableDevices.Add(Headphones);
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DeviceListChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(Headphones, _factory.CurrentDevice);
        Assert.False(manager.IsUsingFallbackDevice);
        Assert.Equal(AudioOutputState.Playing, manager.State);
        Assert.True(_factory.Created[^2].IsDisposed);
    }

    [Fact]
    public void OnPreferred_OtherDeviceChanges_OutputUntouched()
    {
        _factory.AvailableDevices.Add(Headphones);
        var manager = Create(Headphones);
        manager.Play();

        _factory.AvailableDevices.Add(Speakers);
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DeviceListChanged);
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Single(_factory.Created);
        Assert.Equal(0, manager.RecoveryCount);
    }

    [Fact]
    public void OnFallback_UnrelatedListChange_OutputUntouched_DefaultChange_Followed()
    {
        var manager = Create(Headphones);
        manager.Play();

        _factory.AvailableDevices.Add(Speakers);
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DeviceListChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);
        Assert.Single(_factory.Created);

        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);
        Assert.Equal(2, _factory.Created.Count);
        Assert.Null(_factory.CurrentDevice);
    }

    [Fact]
    public void ChangePreference_SwitchesAfterDelay_AndKeepsPlaying()
    {
        _factory.AvailableDevices.Add(Speakers);
        var manager = Create(preferred: null);
        manager.Play();

        manager.PreferredDeviceId = Speakers;
        Assert.Null(_factory.CurrentDevice);

        _time.Advance(AudioOutputManager.RecoveryDelay);
        Assert.Equal(Speakers, _factory.CurrentDevice);
        Assert.Equal(AudioOutputState.Playing, manager.State);

        manager.PreferredDeviceId = string.Empty;
        _time.Advance(AudioOutputManager.RecoveryDelay);
        Assert.Null(_factory.CurrentDevice);
        Assert.Null(manager.PreferredDeviceId);
    }

    [Fact]
    public void SamePreference_NothingRecreated()
    {
        _factory.AvailableDevices.Add(Speakers);
        var manager = Create(Speakers);

        manager.PreferredDeviceId = Speakers.ToUpperInvariant();
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Single(_factory.Created);
    }

    [Fact]
    public void NoDeviceAtAll_PreferredReturns_OpensOnIt()
    {
        _factory.HasDevice = false;
        var manager = Create(Headphones);
        Assert.Equal(AudioOutputState.NoDevice, manager.State);

        _factory.AvailableDevices.Add(Headphones);
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DeviceListChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(Headphones, _factory.CurrentDevice);
    }

    private AudioOutputManager Create(string? preferred) =>
        _manager = new AudioOutputManager(_source, _factory, _time, preferredDeviceId: preferred);
}
