using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.Playback.Session;
using VukinamP.Playback.Sleep;

namespace VukinamP.Tests.UI;

/// <summary>Plejer za testove UI-ja: snimak zadaje test, a komande se samo beleže (naziv metode, za neke i argument).</summary>
internal sealed class RecordingPlayer : IPlayer
{
    public RecordingPlayer(PlaylistSet playlists, TransitionSnapshot transition)
        : this(new PlayerSnapshot
        {
            Status = PlayerStatus.Playing,
            Queue = PlayQueue.Empty,
            Playlists = playlists,
            Transition = transition,
        })
    {
    }

    public RecordingPlayer(PlayerSnapshot snapshot) => Snapshot = snapshot;

    public event EventHandler? StateChanged;

    public event EventHandler<PausedAfterFailuresEventArgs>? PausedAfterFailures
    {
        add { }
        remove { }
    }

    public event EventHandler<SleepTimerElapsedEventArgs>? SleepTimerElapsed
    {
        add { }
        remove { }
    }

    public PlayerSnapshot Snapshot { get; private set; }

    /// <summary>Spektar koji vraća <see cref="ReadSpectrum"/>; null znači da se ništa ne čuje.</summary>
    public float[]? Spectrum { get; set; }

    /// <summary>Talasni oblik koji vraća <see cref="ReadWaveform"/>; null znači da se ništa ne čuje.</summary>
    public float[]? Waveform { get; set; }

    public bool ReadSpectrum(Span<float> bands) => CopyTo(Spectrum, bands);

    public bool ReadWaveform(Span<float> samples) => CopyTo(Waveform, samples);

    public List<string> Commands { get; } = [];

    /// <summary>Broj pretplatnika na <see cref="StateChanged"/>.</summary>
    public int StateChangedSubscribers => StateChanged?.GetInvocationList().Length ?? 0;

    public void SetTransition(TransitionSnapshot transition) => SetSnapshot(Snapshot with { Transition = transition });

    /// <summary>Novo stanje plejera i obaveštenje <see cref="StateChanged"/>.</summary>
    public void SetSnapshot(PlayerSnapshot snapshot)
    {
        Snapshot = snapshot;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private static bool CopyTo(float[]? values, Span<float> destination)
    {
        destination.Clear();
        if (values is null)
        {
            return false;
        }

        values.AsSpan(0, Math.Min(values.Length, destination.Length)).CopyTo(destination);
        return true;
    }

    public void PauseTransition() => Commands.Add(nameof(PauseTransition));

    public void ResumeTransition() => Commands.Add(nameof(ResumeTransition));

    public void ResetTransition() => Commands.Add(nameof(ResetTransition));

    public void SetOpenPlaylist(PlaylistId? playlistId) => Commands.Add(nameof(SetOpenPlaylist) + " " + playlistId);

    public void SetTransitionEnabled(bool isEnabled) => Commands.Add(nameof(SetTransitionEnabled) + " " + isEnabled);

    public void SkipToNextPlaylist() => Commands.Add(nameof(SkipToNextPlaylist));

    public void SetTransitionTime(TimeSpan elapsed) => Commands.Add(nameof(SetTransitionTime) + " " + elapsed);

    public void Play() => Commands.Add(nameof(Play));

    public void Pause() => Commands.Add(nameof(Pause));

    public void PlayPause() => Commands.Add(nameof(PlayPause));

    public void Stop() => Commands.Add(nameof(Stop));

    public void Next() => Commands.Add(nameof(Next));

    public void Previous() => Commands.Add(nameof(Previous));

    public void Seek(TimeSpan position) => Commands.Add(nameof(Seek) + " " + position);

    public void SeekBy(TimeSpan offset) => Commands.Add(nameof(SeekBy));

    public void SetVolume(float level) => Commands.Add(nameof(SetVolume));

    public void SetBalance(float balance) => Commands.Add(nameof(SetBalance));

    public void SetMuted(bool muted) => Commands.Add(nameof(SetMuted) + " " + muted);

    public void StartSleepTimer(SleepTimerRequest request) => Commands.Add(nameof(StartSleepTimer) + " " + request.Mode);

    public void CancelSleepTimer() => Commands.Add(nameof(CancelSleepTimer));

    public void SetShuffle(bool enabled) => Commands.Add(nameof(SetShuffle));

    public void SetRepeat(bool enabled) => Commands.Add(nameof(SetRepeat));

    public void PlayTrack(Track track, PlaylistId? fromPlaylist = null) => Commands.Add(nameof(PlayTrack));

    public void Enqueue(Track track) => Commands.Add(nameof(Enqueue));

    public void PlayNext(Track track) => Commands.Add(nameof(PlayNext));

    public void RemoveFromQueue(TrackId trackId) => Commands.Add(nameof(RemoveFromQueue));

    public void MoveInQueue(int fromIndex, int toIndex) => Commands.Add(nameof(MoveInQueue));

    public void ClearQueue() => Commands.Add(nameof(ClearQueue));

    public void MoveTracksInQueue(IReadOnlyList<TrackId> trackIds, int insertIndex) => Commands.Add(nameof(MoveTracksInQueue));

    public void AddTracks(PlaylistId playlistId, IReadOnlyList<Track> tracks) => Commands.Add(nameof(AddTracks));

    public void RemoveTracks(PlaylistId playlistId, IReadOnlyList<TrackId> trackIds) => Commands.Add(nameof(RemoveTracks));

    public void MoveTracks(PlaylistId playlistId, IReadOnlyList<TrackId> trackIds, int insertIndex) => Commands.Add(nameof(MoveTracks));

    public void SortPlaylist(PlaylistId playlistId, PlaylistSortOrder order) => Commands.Add(nameof(SortPlaylist) + " " + order);

    public void Undo() => Commands.Add(nameof(Undo));

    public void AddPlaylist(Playlist playlist) => Commands.Add(nameof(AddPlaylist));

    public void RemovePlaylist(PlaylistId playlistId) => Commands.Add(nameof(RemovePlaylist));

    public void RenamePlaylist(PlaylistId playlistId, string name) => Commands.Add(nameof(RenamePlaylist));

    public void MovePlaylist(PlaylistId playlistId, int toIndex) => Commands.Add(nameof(MovePlaylist));

    public void UpdateTracks(IReadOnlyList<Track> tracks) => Commands.Add(nameof(UpdateTracks));

    public void ClearPlaylist(PlaylistId playlistId) => Commands.Add(nameof(ClearPlaylist));

    public void ClearAll() => Commands.Add(nameof(ClearAll));

    public void SetPlaylists(PlaylistSet playlists, IReadOnlyList<SessionPlaylist>? files = null) => Commands.Add(nameof(SetPlaylists));
}
