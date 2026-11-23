namespace VukinamP.Playback.Session;

/// <summary>
/// Trajno čuvanje cele sesije: stanje (<see cref="ISessionStore"/>) i pesme otvorenih plejlisti (M3U fajlovi).
/// Implementacija je u Infrastructure.
/// </summary>
public interface ISessionSnapshotStore
{
    /// <summary>
    /// Učitava zapamćenu sesiju. Ne baca izuzetak zbog oštećenih ili nepostojećih fajlova: plejlista čiji fajl ne može
    /// da se pročita se izostavlja, a problemi su u rezultatu.
    /// </summary>
    Task<SessionSnapshotLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Upisuje sesiju: prvo izmenjene plejliste, pa stanje, pa briše fajlove uklonjenih plejlisti. Svaki fajl se upisuje
    /// atomski, pa pad usred čuvanja ostavlja zapamćenu sesiju koja se može učitati.
    /// </summary>
    Task SaveAsync(SessionSnapshot snapshot, CancellationToken cancellationToken = default);
}
