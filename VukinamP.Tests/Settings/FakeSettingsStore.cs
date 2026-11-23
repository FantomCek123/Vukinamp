using VukinamP.Core.Settings;

namespace VukinamP.Tests.Settings;

/// <summary>Store u memoriji: pamti svaki upis i može da simulira grešku.</summary>
internal sealed class FakeSettingsStore : ISettingsStore
{
    public SettingsLoadResult LoadResult { get; set; } =
        new(new Dictionary<string, object>(), SettingsLoadSource.Initial, []);

    public List<IReadOnlyDictionary<string, object>> Saved { get; } = [];

    /// <summary>Koliko sledećih upisa baca izuzetak.</summary>
    public int FailingSaves { get; set; }

    public int SaveAttempts { get; private set; }

    public Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(LoadResult);

    public Task SaveAsync(IReadOnlyDictionary<string, object> values, CancellationToken cancellationToken = default)
    {
        SaveAttempts++;
        if (FailingSaves > 0)
        {
            FailingSaves--;
            return Task.FromException(new IOException("Disk nije dostupan."));
        }

        Saved.Add(values);
        return Task.CompletedTask;
    }
}
