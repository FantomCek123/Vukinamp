using Microsoft.Extensions.Time.Testing;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Session;

namespace VukinamP.Tests.Playback;

public sealed class PeriodicSessionSaverTests
{
    private static readonly TimeSpan Interval = SessionSaveOptions.DefaultInterval;
    private static readonly TimeSpan JustBefore = Interval - TimeSpan.FromSeconds(1);

    /// <summary>Store u memoriji; <see cref="OnSave"/> može da baci izuzetak ili da zadrži upis.</summary>
    private sealed class FakeStore : ISessionSnapshotStore
    {
        public List<SessionSnapshot> Saved { get; } = [];

        public Func<SessionSnapshot, Task>? OnSave { get; set; }

        public Task<SessionSnapshotLoadResult> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SessionSnapshotLoadResult(SessionSnapshot.Initial, SessionLoadSource.Initial, []));

        public async Task SaveAsync(SessionSnapshot state, CancellationToken cancellationToken = default)
        {
            if (OnSave is { } onSave)
            {
                await onSave(state);
            }

            Saved.Add(state);
        }
    }

    private sealed class Fixture
    {
        public FakeTimeProvider Time { get; } = new();

        public FakeStore Store { get; } = new();

        public SessionSnapshot Current { get; set; } = State(1);

        public PeriodicSessionSaver Create(SessionSnapshot? lastSaved = null) =>
            new(Store, () => Current, Time, SessionSaveOptions.Default, lastSaved);
    }

    private static SessionSnapshot State(int seconds) =>
        new(PlaylistSet.Empty, PlaybackSessionState.Initial with { ResumePosition = TimeSpan.FromSeconds(seconds) });

    [Fact]
    public async Task NotStarted_DoesNotSave()
    {
        var fixture = new Fixture();
        await using var saver = fixture.Create();

        fixture.Time.Advance(Interval * 3);

        Assert.Empty(fixture.Store.Saved);
    }

    [Fact]
    public async Task Started_SavesEveryInterval()
    {
        var fixture = new Fixture();
        await using var saver = fixture.Create();
        saver.Start();

        fixture.Time.Advance(JustBefore);
        Assert.Empty(fixture.Store.Saved);

        fixture.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal<SessionSnapshot>([fixture.Current], fixture.Store.Saved);
    }

    [Fact]
    public async Task UnchangedState_IsNotSavedAgain()
    {
        var fixture = new Fixture();
        await using var saver = fixture.Create();
        saver.Start();

        fixture.Time.Advance(Interval * 3);

        Assert.Single(fixture.Store.Saved);
    }

    [Fact]
    public async Task ChangedState_IsSavedOnNextTick()
    {
        var fixture = new Fixture();
        await using var saver = fixture.Create();
        saver.Start();
        fixture.Time.Advance(Interval);

        fixture.Current = State(2);
        fixture.Time.Advance(Interval);

        Assert.Equal<SessionSnapshot>([State(1), State(2)], fixture.Store.Saved);
    }

    [Fact]
    public async Task ChangedPlaylists_WithSameState_AreSaved()
    {
        var fixture = new Fixture();
        await using var saver = fixture.Create();
        saver.Start();
        fixture.Time.Advance(Interval);

        var playlists = new PlaylistSet([Playlist.Create("A")]);
        fixture.Current = new SessionSnapshot(playlists, fixture.Current.State);
        fixture.Time.Advance(Interval);

        Assert.Equal(2, fixture.Store.Saved.Count);
        Assert.Same(playlists, fixture.Store.Saved[^1].Playlists);
    }

    [Fact]
    public async Task LastSavedState_IsNotRewritten()
    {
        var fixture = new Fixture();
        await using var saver = fixture.Create(lastSaved: fixture.Current);
        saver.Start();

        fixture.Time.Advance(Interval);

        Assert.Empty(fixture.Store.Saved);
    }

    [Fact]
    public async Task FailedSave_IsRetriedOnNextTick()
    {
        var fixture = new Fixture();
        var failures = 1;
        fixture.Store.OnSave = _ => failures-- > 0 ? throw new IOException("Disk je pun.") : Task.CompletedTask;
        await using var saver = fixture.Create();
        saver.Start();

        fixture.Time.Advance(Interval);
        Assert.Empty(fixture.Store.Saved);

        fixture.Time.Advance(Interval);
        Assert.Single(fixture.Store.Saved);
    }

    [Fact]
    public async Task UpdateOptions_ChangesInterval()
    {
        var fixture = new Fixture();
        await using var saver = fixture.Create();
        saver.Start();

        saver.UpdateOptions(new SessionSaveOptions { Interval = TimeSpan.FromSeconds(10) });
        fixture.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Single(fixture.Store.Saved);
        Assert.Equal(TimeSpan.FromSeconds(10), saver.Options.Interval);
    }

    [Fact]
    public async Task TickDuringSlowSave_IsSkipped()
    {
        var fixture = new Fixture();
        var release = new TaskCompletionSource();
        fixture.Store.OnSave = _ => release.Task;
        await using var saver = fixture.Create();
        saver.Start();

        fixture.Time.Advance(Interval);
        fixture.Current = State(2);
        fixture.Time.Advance(Interval);

        fixture.Store.OnSave = null;
        release.SetResult();
        await saver.SaveNowAsync();

        // Prvi upis (zadržan) i upis novog stanja posle oslobađanja; drugi otkucaj je preskočen.
        Assert.Equal<SessionSnapshot>([State(1), State(2)], fixture.Store.Saved);
    }

    [Fact]
    public async Task SaveNowAsync_SavesImmediately_OnlyWhenChanged()
    {
        var fixture = new Fixture();
        await using var saver = fixture.Create();

        Assert.True(await saver.SaveNowAsync());
        Assert.False(await saver.SaveNowAsync());
        Assert.Single(fixture.Store.Saved);
    }

    [Fact]
    public async Task SaveNowAsync_Error_IsPropagated()
    {
        var fixture = new Fixture();
        fixture.Store.OnSave = _ => throw new IOException("Disk je pun.");
        var saver = fixture.Create();

        await Assert.ThrowsAsync<IOException>(() => saver.SaveNowAsync());

        fixture.Store.OnSave = null;
        await saver.DisposeAsync();
    }

    [Fact]
    public async Task DisposeAsync_SavesFinalState_AndStopsTimer()
    {
        var fixture = new Fixture();
        var saver = fixture.Create();
        saver.Start();

        await saver.DisposeAsync();
        fixture.Current = State(2);
        fixture.Time.Advance(Interval * 2);

        Assert.Equal<SessionSnapshot>([State(1)], fixture.Store.Saved);
    }

    [Fact]
    public async Task DisposeAsync_SaveError_IsNotThrown()
    {
        var fixture = new Fixture();
        fixture.Store.OnSave = _ => throw new IOException("Disk je pun.");
        var saver = fixture.Create();

        await saver.DisposeAsync();

        Assert.Empty(fixture.Store.Saved);
    }

    [Fact]
    public async Task Start_AfterDispose_Throws()
    {
        var fixture = new Fixture();
        var saver = fixture.Create();
        await saver.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(saver.Start);
    }
}
