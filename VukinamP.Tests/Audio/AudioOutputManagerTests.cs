using System.Runtime.InteropServices;
using Microsoft.Extensions.Time.Testing;
using NAudio.Wave;
using VukinamP.Audio.Output;

namespace VukinamP.Tests.Audio;

public sealed class AudioOutputManagerTests : IDisposable
{
    // AUDCLNT_E_DEVICE_INVALIDATED: uređaj je izvučen.
    private const int AudioDeviceInvalidated = unchecked((int)0x88890004);

    // AUDCLNT_E_DEVICE_IN_USE: uređaj je zauzet (drugi program u ekskluzivnom režimu).
    private const int AudioDeviceInUse = unchecked((int)0x8889000A);

    private readonly FakeTimeProvider _time = new();
    private readonly FakeAudioOutputFactory _factory = new();
    private readonly IWaveProvider _source = new FloatWaveProvider(new ConstantSampleProvider(0.5f));
    private AudioOutputManager? _manager;

    private AudioOutputManager Manager => _manager ??= new AudioOutputManager(_source, _factory, _time);

    public void Dispose() => _manager?.Dispose();

    [Fact]
    public void New_OpensOutputOnSourceWithoutPlaying()
    {
        Assert.Equal(AudioOutputState.Stopped, Manager.State);
        Assert.Single(_factory.Created);
        Assert.Same(_source, _factory.Current.Source);
        Assert.Equal(0, _factory.Current.PlayCount);
    }

    [Fact]
    public void PlayAndPause_ControlOutput()
    {
        Manager.Play();
        Assert.Equal(AudioOutputState.Playing, Manager.State);

        Manager.Pause();
        Assert.Equal(AudioOutputState.Paused, Manager.State);

        Manager.Play();
        Assert.Equal(AudioOutputState.Playing, Manager.State);
        Assert.Single(_factory.Created);
    }

    [Fact]
    public void DeviceLost_WhilePlaying_RecreatesOutputOnSameSourceAndKeepsPlaying()
    {
        Manager.Play();
        var lost = _factory.Current;

        lost.FailDevice(Marshal.GetExceptionForHR(AudioDeviceInvalidated));
        Assert.Single(_factory.Created);

        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(2, _factory.Created.Count);
        Assert.True(lost.IsDisposed);
        Assert.Same(_source, _factory.Current.Source);
        Assert.Equal(AudioOutputState.Playing, Manager.State);
        Assert.Equal(1, Manager.RecoveryCount);
    }

    [Fact]
    public void DeviceLost_WhilePaused_RecreatesWithoutPlaying()
    {
        Manager.Play();
        Manager.Pause();

        _factory.Current.FailDevice();
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(2, _factory.Created.Count);
        Assert.Equal(AudioOutputState.Stopped, Manager.State);
        Assert.Equal(0, _factory.Current.PlayCount);
    }

    [Fact]
    public void DefaultDeviceChanged_MovesToNewDevice()
    {
        Manager.Play();

        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(2, _factory.Created.Count);
        Assert.True(_factory.Created[0].IsDisposed);
        Assert.Equal(AudioOutputState.Playing, Manager.State);
    }

    [Fact]
    public void BurstOfNotifications_RecreatesOnce()
    {
        Manager.Play();

        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay / 2);
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        _factory.Current.FailDevice();
        _time.Advance(AudioOutputManager.RecoveryDelay / 2);

        Assert.Single(_factory.Created);

        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(2, _factory.Created.Count);
        Assert.Equal(1, Manager.RecoveryCount);
    }

    [Fact]
    public void DeviceListChanged_WithWorkingOutput_DoesNothing()
    {
        Manager.Play();

        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DeviceListChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Single(_factory.Created);
    }

    [Fact]
    public void NoDevice_WaitsAndRecoversWhenDeviceAppears()
    {
        _factory.HasDevice = false;

        Assert.Equal(AudioOutputState.NoDevice, Manager.State);
        Manager.Play();
        Assert.Equal(AudioOutputState.NoDevice, Manager.State);

        _factory.HasDevice = true;
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DeviceListChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(AudioOutputState.Playing, Manager.State);
        Assert.Same(_source, _factory.Current.Source);
    }

    [Fact]
    public void Play_WithoutOutput_TriesToOpenAgainAtOnce()
    {
        _factory.HasDevice = false;
        _ = Manager.State;
        _factory.HasDevice = true;

        Manager.Play();

        Assert.Equal(AudioOutputState.Playing, Manager.State);
    }

    [Fact]
    public void InitFails_IsNoDeviceAndOutputIsClosed()
    {
        _factory.NextInitException = Marshal.GetExceptionForHR(AudioDeviceInUse);

        Assert.Equal(AudioOutputState.NoDevice, Manager.State);
        Assert.True(_factory.Current.IsDisposed);
    }

    [Fact]
    public void StoppedEventFromOldOutput_IsIgnored()
    {
        Manager.Play();
        var old = _factory.Current;
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);

        old.FailDevice();
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.Equal(2, _factory.Created.Count);
    }

    [Fact]
    public void Dispose_ClosesOutputAndIgnoresLaterNotifications()
    {
        Manager.Play();
        var output = _factory.Current;

        Manager.Dispose();
        _factory.RaiseDeviceChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        _time.Advance(AudioOutputManager.RecoveryDelay);

        Assert.True(output.IsDisposed);
        Assert.Single(_factory.Created);
        Assert.Throws<ObjectDisposedException>(Manager.Play);
    }
}
