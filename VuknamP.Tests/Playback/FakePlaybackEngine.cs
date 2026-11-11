using VuknamP.Core.Engine;
using VuknamP.Core.Media;

namespace VuknamP.Tests.Playback;

/// <summary>
/// Engine bez zvuka: beleži komande, priprema odmah (ili čeka zadatu kapiju) i kraj pesme javlja kad test kaže.
/// Fajl iz <see cref="FailingPaths"/> ne može da se otvori, a iz <see cref="BrokenPaths"/> se otvori, ali dekoder
/// pukne pre ijednog zvuka.
/// </summary>
internal sealed class FakePlaybackEngine : IPlaybackEngine
{
    private readonly Lock _gate = new();
    private readonly List<FakeEngineTrack> _prepared = [];
    private readonly List<IEngineTrack> _played = [];
    private readonly List<TimeSpan> _seeks = [];

    public event EventHandler<EngineTrackEndedEventArgs>? TrackEnded;

    public float Volume { get; set; } = 1f;

    public float Balance { get; set; }

    public TimeSpan TrackDuration { get; set; } = TimeSpan.FromMinutes(3);

    public HashSet<string> FailingPaths { get; } = [];

    public HashSet<string> BrokenPaths { get; } = [];

    /// <summary>Priprema fajla sa ovom putanjom čeka dok se kapija ne otvori.</summary>
    public Dictionary<string, TaskCompletionSource> Gates { get; } = [];

    public IReadOnlyList<FakeEngineTrack> Prepared
    {
        get
        {
            lock (_gate)
            {
                return [.. _prepared];
            }
        }
    }

    public IReadOnlyList<IEngineTrack> Played
    {
        get
        {
            lock (_gate)
            {
                return [.. _played];
            }
        }
    }

    public IReadOnlyList<TimeSpan> Seeks
    {
        get
        {
            lock (_gate)
            {
                return [.. _seeks];
            }
        }
    }

    public FakeEngineTrack? Current { get; private set; }

    public int PauseCount { get; private set; }

    public int ResumeCount { get; private set; }

    public int StopCount { get; private set; }

    public async Task<IEngineTrack> PrepareAsync(PlayableMedia media, TimeSpan startPosition, CancellationToken cancellationToken = default)
    {
        if (FailingPaths.Contains(media.FilePath))
        {
            throw new MediaOpenException($"Fajl '{media.FilePath}' ne postoji.", MediaOpenError.NotFound);
        }

        if (Gates.TryGetValue(media.FilePath, out var gate))
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        var track = new FakeEngineTrack(media, startPosition, TrackDuration);
        if (BrokenPaths.Contains(media.FilePath))
        {
            track.Error = new IOException("Dekoder je pukao.");
            track.DecodedDuration = TimeSpan.Zero;
        }

        lock (_gate)
        {
            _prepared.Add(track);
        }

        return track;
    }

    public void Play(IEngineTrack track)
    {
        lock (_gate)
        {
            _played.Add(track);
        }

        Current = (FakeEngineTrack)track;
    }

    public Task SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _seeks.Add(position);
        }

        if (Current is { } current)
        {
            current.Position = position;
        }

        return Task.CompletedTask;
    }

    public void Pause() => PauseCount++;

    public void Resume() => ResumeCount++;

    public void Stop()
    {
        StopCount++;
        Current = null;
    }

    /// <summary>Pesma je došla do kraja (javlja se kao sa niti engine-a).</summary>
    public void EndTrack(IEngineTrack track, Exception? error = null)
    {
        ((FakeEngineTrack)track).IsDone = true;
        TrackEnded?.Invoke(this, new EngineTrackEndedEventArgs(track, error));
    }
}
