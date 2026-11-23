using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Playback.Session;

namespace VukinamP.Infrastructure.Session;

/// <summary>
/// Cela sesija na disku: stanje u <c>session.json</c> (<see cref="ISessionStore"/>) i pesme otvorenih plejlisti u M3U
/// fajlovima (<see cref="SessionPlaylistStore"/>).
/// </summary>
/// <remarks>
/// <para>
/// Čuvanje ide redom: izmenjene plejliste, pa stanje (sa fajlovima svih plejlisti), pa brisanje fajlova uklonjenih
/// plejlisti. Svaki fajl se upisuje atomski. Pad posle upisa plejliste a pre stanja ostavlja staro stanje koje pokazuje
/// na postojeće fajlove (nova plejlista je samo fajl viška), a brisanje posle stanja znači da sesija nikad ne pokazuje
/// na obrisan fajl.
/// </para>
/// <para>Upisi se ne preklapaju (periodično čuvanje, čuvanje pri odjavi iz Windowsa i pri izlasku dele isti store).</para>
/// </remarks>
public sealed partial class SessionSnapshotStore : ISessionSnapshotStore, IDisposable
{
    private readonly ISessionStore _state;
    private readonly SessionPlaylistStore _playlists;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <param name="state">Store stanja sesije (<see cref="JsonSessionStore"/>); vlasnik ostaje pozivalac.</param>
    /// <param name="playlists">Fajlovi plejlisti.</param>
    /// <param name="logger">Log za probleme pri učitavanju plejlisti.</param>
    public SessionSnapshotStore(ISessionStore state, SessionPlaylistStore playlists, ILogger<SessionSnapshotStore>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(playlists);

        _state = state;
        _playlists = playlists;
        _logger = logger ?? NullLogger<SessionSnapshotStore>.Instance;
    }

    public async Task<SessionSnapshotLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var stateResult = await _state.LoadAsync(cancellationToken).ConfigureAwait(false);
            var playlistResult = await _playlists.LoadAsync(stateResult.State.Playlists, cancellationToken).ConfigureAwait(false);

            foreach (var issue in playlistResult.Issues)
            {
                LogPlaylistIssue(_logger, issue);
            }

            // Izostavljene plejliste nestaju i iz stanja; njihove cikluse i kredite kontroler uklanja pri usklađivanju.
            var state = stateResult.State with { Playlists = playlistResult.Files };
            return new SessionSnapshotLoadResult(
                new SessionSnapshot(playlistResult.Playlists, state),
                stateResult.Source,
                [.. stateResult.Issues, .. playlistResult.Issues]);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(SessionSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var files = await _playlists.WriteAsync(snapshot.Playlists, snapshot.State.Playlists, cancellationToken)
                .ConfigureAwait(false);
            await _state.SaveAsync(snapshot.State with { Playlists = files }, cancellationToken).ConfigureAwait(false);
            _playlists.DeleteRemoved(snapshot.Playlists);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Učitavanje plejlisti sesije: {Issue}")]
    private static partial void LogPlaylistIssue(ILogger logger, string issue);
}
