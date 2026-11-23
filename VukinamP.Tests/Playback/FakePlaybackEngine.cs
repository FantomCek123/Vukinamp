using VukinamP.Core.Engine;
using VukinamP.Core.Media;

namespace VukinamP.Tests.Playback;

/// <summary>
/// Engine bez zvuka: beleži komande, priprema odmah (ili čeka zadatu kapiju) i kraj pesme javlja kad test kaže.
/// Fajl iz <see cref="FailingPaths"/> ne može da se otvori, a iz <see cref="BrokenPaths"/> se otvori, ali dekoder
/// pukne pre ijednog zvuka. Zakazana pesma kreće kad test kaže (<see cref="StartScheduled"/>) ili na kraju trenutne.
/// </summary>
internal sealed class FakePlaybackEngine : IPlaybackEngine
{
    private readonly Lock _gate = new();
    private readonly List<FakeEngineTrack> _prepared = [];
    private readonly List<IEngineTrack> _played = [];
    private readonly List<IEngineTrack> _started = [];
    private readonly List<TimeSpan> _seeks = [];

    public event EventHandler<EngineTrackEndedEventArgs>? TrackEnded;

    public event EventHandler<EngineTrackStartedEventArgs>? TrackStarted;

    public float Volume { get; set; } = 1f;

    public float Balance { get; set; }

    public TimeSpan CrossfadeDuration { get; set; }

    public static readonly TimeSpan DefaultOutputLatency = TimeSpan.FromMilliseconds(120);

    public TimeSpan OutputLatency { get; } = DefaultOutputLatency;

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

    /// <summary>Pesme puštene sa <see cref="Play"/> (odmah).</summary>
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

    /// <summary>Zakazane pesme koje su krenule same (prelaz u engine-u).</summary>
    public IReadOnlyList<IEngineTrack> Started
    {
        get
        {
            lock (_gate)
            {
                return [.. _started];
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

    /// <summary>Pesma zakazana posle trenutne, koja još nije krenula.</summary>
    public FakeEngineTrack? Scheduled { get; private set; }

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
            ((FakeEngineTrack)track).GainWhenStarted ??= ((FakeEngineTrack)track).GainDecibels;
        }

        if (ReferenceEquals(track, Scheduled))
        {
            Scheduled = null;
        }

        Current = (FakeEngineTrack)track;
    }

    public void ScheduleNext(IEngineTrack track)
    {
        var fake = (FakeEngineTrack)track;
        lock (_gate)
        {
            fake.GainWhenStarted ??= fake.GainDecibels;
        }

        Scheduled = fake;
    }

    public bool Unschedule(IEngineTrack track)
    {
        if (!ReferenceEquals(track, Scheduled))
        {
            return false;
        }

        Scheduled = null;
        return true;
    }

    public void SetTrackGain(IEngineTrack track, double gainDecibels)
    {
        var fake = (FakeEngineTrack)track;
        lock (_gate)
        {
            fake.GainDecibels = gainDecibels;
            fake.GainHistory.Add(gainDecibels);
        }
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
        Scheduled = null;
    }

    /// <summary>
    /// Pesma je došla do kraja (javlja se kao sa niti engine-a). Ako je posle nje zakazana pesma, ona kreće
    /// (gapless prelaz), a kraj se ne javlja.
    /// </summary>
    public void EndTrack(IEngineTrack track, Exception? error = null)
    {
        ((FakeEngineTrack)track).IsDone = true;

        if (Scheduled is not null && ReferenceEquals(track, Current))
        {
            StartScheduled();
            return;
        }

        TrackEnded?.Invoke(this, new EngineTrackEndedEventArgs(track, error));
    }

    /// <summary>
    /// Zakazana pesma kreće sama (početak crossfade-a) i postaje trenutna. Bez <paramref name="raiseEvent"/> poruka o
    /// tome stiže tek sa <see cref="RaiseTrackStarted"/>, kao kad kontroler nešto uradi pre nego što je primi.
    /// </summary>
    public FakeEngineTrack StartScheduled(bool raiseEvent = true)
    {
        var track = Scheduled ?? throw new InvalidOperationException("Nijedna pesma nije zakazana.");
        Scheduled = null;
        Current = track;

        lock (_gate)
        {
            _started.Add(track);
        }

        if (raiseEvent)
        {
            RaiseTrackStarted(track);
        }

        return track;
    }

    public void RaiseTrackStarted(IEngineTrack track) =>
        TrackStarted?.Invoke(this, new EngineTrackStartedEventArgs(track));
}
