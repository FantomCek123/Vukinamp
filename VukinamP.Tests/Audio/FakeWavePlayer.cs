using NAudio.Wave;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Audio izlaz bez uređaja i bez sopstvene niti: test čita izvor sam, kao audio nit. Kao WASAPI izlaz bez
/// sinhronizacionog konteksta, <see cref="Stop"/> javlja <see cref="PlaybackStopped"/> pre nego što se vrati.
/// </summary>
internal sealed class FakeWavePlayer : IWavePlayer
{
    public event EventHandler<StoppedEventArgs>? PlaybackStopped;

    public IWaveProvider? Source { get; private set; }

    public PlaybackState PlaybackState { get; private set; } = PlaybackState.Stopped;

    public float Volume { get; set; } = 1f;

    public WaveFormat OutputWaveFormat => Source?.WaveFormat ?? throw new InvalidOperationException("Izlaz nije inicijalizovan.");

    public int PlayCount { get; private set; }

    public bool IsDisposed { get; private set; }

    /// <summary>Izuzetak koji <see cref="Init"/> baca (npr. uređaj zauzet).</summary>
    public Exception? InitException { get; init; }

    public void Init(IWaveProvider waveProvider)
    {
        if (InitException is not null)
        {
            throw InitException;
        }

        Source = waveProvider;
    }

    public void Play()
    {
        PlayCount++;
        PlaybackState = PlaybackState.Playing;
    }

    public void Pause()
    {
        if (PlaybackState == PlaybackState.Playing)
        {
            PlaybackState = PlaybackState.Paused;
        }
    }

    public void Stop()
    {
        if (PlaybackState != PlaybackState.Stopped)
        {
            PlaybackState = PlaybackState.Stopped;
            PlaybackStopped?.Invoke(this, new StoppedEventArgs());
        }
    }

    /// <summary>Uređaj je otkazao (izvučene slušalice): izlaz staje sam i javlja grešku.</summary>
    public void FailDevice(Exception? error = null)
    {
        PlaybackState = PlaybackState.Stopped;
        PlaybackStopped?.Invoke(this, new StoppedEventArgs(error));
    }

    public void Dispose()
    {
        Stop();
        IsDisposed = true;
    }
}
