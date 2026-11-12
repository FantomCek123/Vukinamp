using VuknamP.Core.Playlists;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Player;
using VuknamP.Playback.Playlists;
using VuknamP.Playback.Queueing;
using VuknamP.Playback.Session;

namespace VuknamP.Tests.UI.TransitionWindow;

/// <summary>Plejer za testove prozora: snimak zadaje test, a komande se samo beleže (naziv metode).</summary>
internal sealed class RecordingPlayer : IPlayer
{
    public RecordingPlayer(PlaylistSet playlists, TransitionSnapshot transition) =>
        Snapshot = new PlayerSnapshot
        {
            Status = PlayerStatus.Playing,
            Queue = PlayQueue.Empty,
            Playlists = playlists,
            Transition = transition,
        };

    public event EventHandler? StateChanged;

    public event EventHandler<PausedAfterFailuresEventArgs>? PausedAfterFailures
    {
        add { }
        remove { }
    }

    public PlayerSnapshot Snapshot { get; private set; }

    public List<string> Commands { get; } = [];

    public void SetTransition(TransitionSnapshot transition)
    {
        Snapshot = Snapshot with { Transition = transition };
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void PauseTransition() => Commands.Add(nameof(PauseTransition));

    public void ResumeTransition() => Commands.Add(nameof(ResumeTransition));

    public void ResetTransition() => Commands.Add(nameof(ResetTransition));

    public void SkipToNextPlaylist() => Commands.Add(nameof(SkipToNextPlaylist));

    public void SetTransitionTime(TimeSpan elapsed) => Commands.Add(nameof(SetTransitionTime) + " " + elapsed);

    public void Play() => Commands.Add(nameof(Play));

    public void Pause() => Commands.Add(nameof(Pause));

    public void PlayPause() => Commands.Add(nameof(PlayPause));

    public void Stop() => Commands.Add(nameof(Stop));

    public void Next() => Commands.Add(nameof(Next));

    public void Previous() => Commands.Add(nameof(Previous));

    public void Seek(TimeSpan position) => Commands.Add(nameof(Seek));

    public void SeekBy(TimeSpan offset) => Commands.Add(nameof(SeekBy));

    public void SetVolume(float level) => Commands.Add(nameof(SetVolume));

    public void SetBalance(float balance) => Commands.Add(nameof(SetBalance));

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

    public void AddPlaylist(Playlist playlist) => Commands.Add(nameof(AddPlaylist));

    public void RemovePlaylist(PlaylistId playlistId) => Commands.Add(nameof(RemovePlaylist));

    public void RenamePlaylist(PlaylistId playlistId, string name) => Commands.Add(nameof(RenamePlaylist));

    public void MovePlaylist(PlaylistId playlistId, int toIndex) => Commands.Add(nameof(MovePlaylist));

    public void UpdateTracks(IReadOnlyList<Track> tracks) => Commands.Add(nameof(UpdateTracks));

    public void ClearPlaylist(PlaylistId playlistId) => Commands.Add(nameof(ClearPlaylist));

    public void ClearAll() => Commands.Add(nameof(ClearAll));

    public void SetPlaylists(PlaylistSet playlists, IReadOnlyList<SessionPlaylist>? files = null) => Commands.Add(nameof(SetPlaylists));
}
