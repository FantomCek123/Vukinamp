using VukinamP.UI.Instances;

namespace VukinamP.Tests.UI.Instances;

public sealed class SingleInstanceGuardTests
{
    [Fact]
    public void Held_OtherAttemptFails_ReleasedThenSucceeds()
    {
        var name = UniqueMutexName();
        var first = SingleInstanceGuard.TryAcquire(name, TimeSpan.Zero);
        Assert.NotNull(first);

        // Mutex je rekurzivan za nit koja ga drži, pa druga instanca mora da bude na drugoj niti.
        Assert.False(OnOtherThread(() => TryAcquireAndRelease(name)));

        first.Dispose();
        Assert.True(OnOtherThread(() => TryAcquireAndRelease(name)));
    }

    [Fact]
    public void AbandonedByCrashedOwner_Acquired()
    {
        var name = UniqueMutexName();

        // Vlasnik "pada": nit uzme mutex i završi se bez oslobađanja.
        OnOtherThread(() => SingleInstanceGuard.TryAcquire(name, TimeSpan.Zero) is not null);

        using var guard = SingleInstanceGuard.TryAcquire(name, TimeSpan.FromSeconds(1));
        Assert.NotNull(guard);
    }

    [Fact]
    public void Dispose_Twice_NoError()
    {
        var guard = SingleInstanceGuard.TryAcquire(UniqueMutexName(), TimeSpan.Zero);
        Assert.NotNull(guard);

        guard.Dispose();
        guard.Dispose();
    }

    internal static string UniqueMutexName() => @"Local\VukinamP-test-" + Guid.NewGuid().ToString("N");

    internal static bool OnOtherThread(Func<bool> action)
    {
        var result = false;
        var thread = new Thread(() => result = action());
        thread.Start();
        thread.Join();
        return result;
    }

    private static bool TryAcquireAndRelease(string name)
    {
        using var guard = SingleInstanceGuard.TryAcquire(name, TimeSpan.Zero);
        return guard is not null;
    }
}
