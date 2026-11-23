namespace VukinamP.UI.Instances;

/// <summary>
/// Odluka pri pokretanju: ako niko ne drži mutex, ovo je prva instanca; inače se izvori predaju prvoj, koja izdiže
/// svoj prozor. Ako prva instanca ne odgovara (upravo se gasi), pokušava se ponovo dok ne istekne rok, pa se mutex
/// preuzme čim se oslobodi.
/// </summary>
public sealed class InstanceStartup : IDisposable
{
    /// <summary>Koliko se ukupno pokušava pre nego što se odustane.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    // Jedan pokušaj slanja i jedno čekanje na mutex; zajedno daju krug ponavljanja.
    private static readonly TimeSpan SendAttemptTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan MutexWait = TimeSpan.FromMilliseconds(500);

    private InstanceStartup(InstanceRole role, SingleInstanceGuard? guard)
    {
        Role = role;
        Guard = guard;
    }

    public InstanceRole Role { get; }

    /// <summary>Mutex prve instance (samo za <see cref="InstanceRole.Primary"/>); oslobađa se pri izlasku.</summary>
    public SingleInstanceGuard? Guard { get; }

    public static InstanceStartup Start(InstanceKey key, IReadOnlyList<string> sources, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(sources);

        var deadline = DateTime.UtcNow + timeout;
        var wait = TimeSpan.Zero;
        while (true)
        {
            if (SingleInstanceGuard.TryAcquire(key.MutexName, wait) is { } guard)
            {
                return new InstanceStartup(InstanceRole.Primary, guard);
            }

            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                return new InstanceStartup(InstanceRole.Unresponsive, guard: null);
            }

            if (InstanceMessageClient.TrySend(key.PipeName, sources, Min(remaining, SendAttemptTimeout)))
            {
                return new InstanceStartup(InstanceRole.Forwarded, guard: null);
            }

            wait = Min(Max(deadline - DateTime.UtcNow, TimeSpan.Zero), MutexWait);
        }
    }

    public void Dispose() => Guard?.Dispose();

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
