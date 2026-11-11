using NAudio.Wave;

namespace VuknamP.Tests.Audio;

/// <summary>
/// Audio izlaz bez uređaja. Kao WASAPI izlaz bez sinhronizacionog konteksta, <see cref="Stop"/> javlja
/// <see cref="PlaybackStopped"/> pre nego što se vrati.
/// </summary>
internal sealed class FakeWavePlayer : IWavePlayer
{
    private const int ReadBufferBytes = 4096;

    public event EventHandler<StoppedEventArgs>? PlaybackStopped;

    public IWaveProvider? Source { get; private set; }

    public PlaybackState PlaybackState { get; private set; } = PlaybackState.Stopped;

    public float Volume { get; set; } = 1f;

    public WaveFormat OutputWaveFormat => Source?.WaveFormat ?? throw new InvalidOperationException("Izlaz nije inicijalizovan.");

    public int PlayCount { get; private set; }

    public bool IsDisposed { get; private set; }

    /// <summary>Izuzetak koji <see cref="Init"/> baca (npr. nema uređaja).</summary>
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

    /// <summary>Čita iz izvora kao audio nit; vraća broj pročitanih bajtova.</summary>
    public int ReadBytes(int count)
    {
        var source = Source ?? throw new InvalidOperationException("Izlaz nije inicijalizovan.");
        var buffer = new byte[ReadBufferBytes];
        var total = 0;

        while (total < count)
        {
            var read = source.Read(buffer, 0, Math.Min(buffer.Length, count - total));
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    /// <summary>Izvor je došao do kraja ili je izlaz pukao: izlaz staje sam i javlja to.</summary>
    public void FinishPlayback(Exception? error = null)
    {
        ReadBytes(int.MaxValue);
        PlaybackState = PlaybackState.Stopped;
        PlaybackStopped?.Invoke(this, new StoppedEventArgs(error));
    }

    public void Dispose()
    {
        Stop();
        IsDisposed = true;
    }
}
