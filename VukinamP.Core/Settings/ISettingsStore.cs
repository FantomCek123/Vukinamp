namespace VukinamP.Core.Settings;

/// <summary>Trajno čuvanje podešavanja. Implementacija (JSON fajl) je u Infrastructure.</summary>
public interface ISettingsStore
{
    /// <summary>
    /// Učitava zapamćene vrednosti. Ne baca izuzetak zbog oštećenog ili nepostojećeg fajla:
    /// tada vraća rezervnu kopiju ili prazan skup vrednosti, a problemi su u rezultatu.
    /// </summary>
    Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Atomski upisuje vrednosti: posle pada ostaje ili staro ili novo stanje, nikad prepolovljen fajl.</summary>
    Task SaveAsync(IReadOnlyDictionary<string, object> values, CancellationToken cancellationToken = default);
}
