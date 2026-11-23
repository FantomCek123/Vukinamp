namespace VukinamP.Playback.Session;

/// <summary>Trajno čuvanje stanja sesije. Implementacija (JSON fajl) je u Infrastructure.</summary>
public interface ISessionStore
{
    /// <summary>
    /// Učitava zapamćeno stanje. Ne baca izuzetak zbog oštećenog ili nepostojećeg fajla:
    /// tada vraća rezervnu kopiju ili početno stanje, a problemi su u rezultatu.
    /// </summary>
    Task<SessionLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Atomski upisuje stanje: posle pada ostaje ili staro ili novo stanje, nikad prepolovljen fajl.</summary>
    Task SaveAsync(PlaybackSessionState state, CancellationToken cancellationToken = default);
}
