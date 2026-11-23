using Microsoft.Extensions.Time.Testing;
using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Infrastructure.Playlists.M3u;
using VukinamP.Infrastructure.Session;
using VukinamP.Playback.History;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Session;
using VukinamP.Playback.Transitions;

namespace VukinamP.Tests.Infrastructure;

public sealed class SessionSnapshotStoreTests : IDisposable
{
    private static readonly Track A1 = new(LocalFileLocation.FromPath(@"C:\Music\A\One.mp3")) { Title = "A1", Artist = "Izvođač" };
    private static readonly Track A2 = new(LocalFileLocation.FromPath(@"C:\Music\A\Two.mp3")) { Title = "A2" };
    private static readonly Track B1 = new(LocalFileLocation.FromPath(@"C:\Music\B\One.flac")) { Title = "B1" };
    private static readonly Track Outside = new(LocalFileLocation.FromPath(@"C:\Other\Single.mp3"));

    private readonly TempDirectory _directory = new();
    private readonly List<IDisposable> _disposables = [];

    public void Dispose()
    {
        foreach (var disposable in _disposables)
        {
            disposable.Dispose();
        }

        _directory.Dispose();
    }

    private string SessionPath => _directory.Combine("data", "session.json");

    private string PlaylistsPath => _directory.Combine("data", "playlists");

    // Nov store je kao novo pokretanje programa: ne zna ništa osim onoga što je na disku.
    private SessionSnapshotStore CreateStore()
    {
        var state = new JsonSessionStore(SessionPath, SessionLocationCodecs.CreateDefault());
        var store = new SessionSnapshotStore(state, new SessionPlaylistStore(PlaylistsPath, M3uLocationCodecs.CreateDefault()));
        _disposables.Add(state);
        _disposables.Add(store);
        return store;
    }

    private static SessionSnapshot RichSnapshot()
    {
        var a = new Playlist(PlaylistId.New(), "A", [A1, A2]);
        var b = new Playlist(PlaylistId.New(), "B", [B1, A1]);
        var set = new PlaylistSet([a, b]);

        var state = PlaybackSessionState.Initial with
        {
            Transition = new TransitionClockState { Elapsed = TimeSpan.FromMinutes(23), IsPaused = true },
            Modes = new PlaybackModes(Shuffle: true, Repeat: true),
            Selection = TrackSelectionState.Empty with
            {
                Queue = new PlayQueue([B1, Outside]),
                History = new PlaybackHistory([A1, B1], position: 1),
                Cycles = PlaybackCycles.Empty.MarkPlayed(A1.Id, set, a.Id).MarkPlayed(B1.Id, set, b.Id),
            },
            ResumePosition = TimeSpan.FromSeconds(83),
        };

        return new SessionSnapshot(set, state);
    }

    [Fact]
    public async Task Load_NothingSaved_ReturnsEmptySession()
    {
        var result = await CreateStore().LoadAsync();

        Assert.Equal(SessionLoadSource.Initial, result.Source);
        Assert.True(result.Snapshot.Playlists.IsEmpty);
        Assert.Empty(result.Snapshot.State.Playlists);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task Save_ThenLoadAfterRestart_RestoresPlaylistsAndState()
    {
        var saved = RichSnapshot();
        await CreateStore().SaveAsync(saved);

        var result = await CreateStore().LoadAsync();
        var snapshot = result.Snapshot;

        Assert.Equal(SessionLoadSource.Main, result.Source);
        Assert.Empty(result.Issues);
        Assert.Equal(saved.Playlists.Playlists.Select(p => (p.Id, p.Name)), snapshot.Playlists.Playlists.Select(p => (p.Id, p.Name)));
        Assert.Equal(["A1", "A2"], snapshot.Playlists[0].Tracks.Select(track => track.Title));
        Assert.Equal("Izvođač", snapshot.Playlists[0].Tracks[0].Artist);
        Assert.Equal(saved.Playlists.Playlists.Select(p => p.Id), snapshot.State.Playlists.Select(file => file.Id));
        Assert.All(snapshot.State.Playlists, file => Assert.StartsWith(PlaylistsPath, file.FilePath, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(saved.State.Transition, snapshot.State.Transition);
        Assert.Equal(saved.State.Modes, snapshot.State.Modes);
        Assert.Equal(saved.State.ResumePosition, snapshot.State.ResumePosition);
        Assert.Equal([B1.Id, Outside.Id], snapshot.State.Selection.Queue.Tracks.Select(track => track.Id));
        Assert.Equal(B1.Id, snapshot.State.Selection.History.Current!.Id);
        Assert.True(snapshot.State.Selection.Cycles.GetCycle(snapshot.Playlists[0].Id).IsPlayed(A1.Id));
    }

    [Fact]
    public async Task Save_RemovedPlaylist_DisappearsFromSessionAndDisk()
    {
        var saved = RichSnapshot();
        var store = CreateStore();
        await store.SaveAsync(saved);
        var removedFile = Path.Combine(PlaylistsPath, saved.Playlists[1].Id + SessionPlaylistStore.FileExtension);
        Assert.True(File.Exists(removedFile));

        var remaining = saved.Playlists.Remove(saved.Playlists[1].Id);
        await store.SaveAsync(new SessionSnapshot(remaining, saved.State));
        var result = await CreateStore().LoadAsync();

        Assert.False(File.Exists(removedFile));
        Assert.Equal([saved.Playlists[0].Id], result.Snapshot.Playlists.Playlists.Select(playlist => playlist.Id));
        Assert.Equal([saved.Playlists[0].Id], result.Snapshot.State.Playlists.Select(file => file.Id));
    }

    [Fact]
    public async Task Save_EditedPlaylist_IsRestoredWithChanges()
    {
        var saved = RichSnapshot();
        var store = CreateStore();
        await store.SaveAsync(saved);

        var edited = saved.Playlists.Replace(saved.Playlists[0].Add(Outside).Rename("Preimenovana"));
        await store.SaveAsync(new SessionSnapshot(edited, saved.State));
        var result = await CreateStore().LoadAsync();

        Assert.Equal("Preimenovana", result.Snapshot.Playlists[0].Name);
        Assert.Equal([A1.Id, A2.Id, Outside.Id], result.Snapshot.Playlists[0].Tracks.Select(track => track.Id));
    }

    [Fact]
    public async Task Load_PlaylistFileDeleted_OtherPlaylistsAndStateStillLoad()
    {
        var saved = RichSnapshot();
        await CreateStore().SaveAsync(saved);
        var deleted = Path.Combine(PlaylistsPath, saved.Playlists[0].Id + SessionPlaylistStore.FileExtension);
        File.Delete(deleted);
        File.Delete(deleted + ".bak");

        var result = await CreateStore().LoadAsync();

        Assert.Equal([saved.Playlists[1].Id], result.Snapshot.Playlists.Playlists.Select(playlist => playlist.Id));
        Assert.Equal([saved.Playlists[1].Id], result.Snapshot.State.Playlists.Select(file => file.Id));
        Assert.Equal(saved.State.Transition, result.Snapshot.State.Transition);
        Assert.NotEmpty(result.Issues);
    }

    [Fact]
    public async Task PeriodicSave_ThenCrash_SessionIsRecovered()
    {
        var time = new FakeTimeProvider();
        var current = RichSnapshot();
        var signaling = new SignalingStore(CreateStore());
        var saver = new PeriodicSessionSaver(signaling, () => current, time, SessionSaveOptions.Default);
        saver.Start();

        time.Advance(SessionSaveOptions.DefaultInterval);
        await signaling.WaitForSaveAsync();

        // "Pad": saver se nikad ne gasi, a nov store (novo pokretanje) čita ono što je periodično upisano.
        var result = await CreateStore().LoadAsync();

        Assert.Equal(SessionLoadSource.Main, result.Source);
        Assert.Equal(current.State.Transition, result.Snapshot.State.Transition);
        Assert.Equal(current.State.Selection.History.Count, result.Snapshot.State.Selection.History.Count);
        Assert.Equal(current.Playlists.Count, result.Snapshot.Playlists.Count);
    }

    /// <summary>Prosleđuje upis pravom store-u i javlja kad je upis završen.</summary>
    private sealed class SignalingStore(ISessionSnapshotStore inner) : ISessionSnapshotStore
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private readonly TaskCompletionSource _saved = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<SessionSnapshotLoadResult> LoadAsync(CancellationToken cancellationToken = default) =>
            inner.LoadAsync(cancellationToken);

        public async Task SaveAsync(SessionSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            await inner.SaveAsync(snapshot, cancellationToken);
            _saved.TrySetResult();
        }

        public Task WaitForSaveAsync() => _saved.Task.WaitAsync(Timeout);
    }
}
