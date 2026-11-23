using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.UI.Instances;

namespace VukinamP.Tests.UI.Instances;

/// <summary>Ceo put pri pokretanju: prva instanca, predaja izvora prvoj, i prva instanca koja se ne javlja.</summary>
public sealed class InstanceStartupTests
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public void NobodyRunning_Primary()
    {
        using var startup = InstanceStartup.Start(UniqueKey(), [], InstanceStartup.DefaultTimeout);

        Assert.Equal(InstanceRole.Primary, startup.Role);
        Assert.NotNull(startup.Guard);
    }

    [Fact]
    public void PrimaryRunning_SecondForwardsSources()
    {
        var key = UniqueKey();
        using var primary = InstanceStartup.Start(key, [], InstanceStartup.DefaultTimeout);
        var received = new BlockingCollection<IReadOnlyList<string>>();
        using var server = new InstanceMessageServer(key.PipeName, NullLogger.Instance, batchWindow: TimeSpan.FromMilliseconds(50));
        server.SetHandler(received.Add, context: null);
        server.Start();

        var role = InstanceRole.Primary;
        SingleInstanceGuardTests.OnOtherThread(() =>
        {
            using var second = InstanceStartup.Start(key, [@"C:\Muzika\a.mp3"], InstanceStartup.DefaultTimeout);
            role = second.Role;
            return true;
        });

        Assert.Equal(InstanceRole.Forwarded, role);
        Assert.True(received.TryTake(out var sources, WaitTimeout));
        Assert.Equal([@"C:\Muzika\a.mp3"], sources);
    }

    [Fact]
    public void PrimaryNotListening_Unresponsive()
    {
        var key = UniqueKey();
        using var primary = InstanceStartup.Start(key, [], InstanceStartup.DefaultTimeout);

        var role = InstanceRole.Primary;
        SingleInstanceGuardTests.OnOtherThread(() =>
        {
            using var second = InstanceStartup.Start(key, [], TimeSpan.FromMilliseconds(300));
            role = second.Role;
            return true;
        });

        Assert.Equal(InstanceRole.Unresponsive, role);
    }

    [Fact]
    public void PrimaryExitsWhileSecondWaits_SecondBecomesPrimary()
    {
        var key = UniqueKey();
        var primaryReady = new ManualResetEventSlim();
        var releasePrimary = new ManualResetEventSlim();
        var primaryThread = new Thread(() =>
        {
            using var primary = InstanceStartup.Start(key, [], InstanceStartup.DefaultTimeout);
            primaryReady.Set();
            releasePrimary.Wait();
        });
        primaryThread.Start();
        Assert.True(primaryReady.Wait(WaitTimeout));

        // Prva se gasi (ne sluša), a mutex pušta malo kasnije.
        var timer = new Timer(_ => releasePrimary.Set(), null, TimeSpan.FromMilliseconds(400), Timeout.InfiniteTimeSpan);
        using var second = InstanceStartup.Start(key, [], InstanceStartup.DefaultTimeout);
        primaryThread.Join();
        timer.Dispose();

        Assert.Equal(InstanceRole.Primary, second.Role);
    }

    private static InstanceKey UniqueKey() => InstanceKey.For(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), "test-user");
}
