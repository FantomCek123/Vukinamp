using VukinamP.Sources.Processes;

namespace VukinamP.Tests.Sources;

/// <summary>Ograničenje istovremenih procesa i isključiv pristup za ažuriranje alata.</summary>
public sealed class ProcessGateTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ShortWait = TimeSpan.FromMilliseconds(100);

    [Fact]
    public async Task Shared_AllowsOnlyCapacityAtOnce()
    {
        using var gate = new ProcessGate(2);

        using var first = await gate.EnterSharedAsync().WaitAsync(Timeout);
        var second = await gate.EnterSharedAsync().WaitAsync(Timeout);
        var third = gate.EnterSharedAsync();

        await Task.Delay(ShortWait);
        Assert.False(third.IsCompleted);

        second.Dispose();
        using var entered = await third.WaitAsync(Timeout);
        Assert.Equal(0, gate.AvailableSlots);
    }

    [Fact]
    public async Task Exclusive_WaitsForSharedAndBlocksNewShared()
    {
        using var gate = new ProcessGate(2);
        var shared = await gate.EnterSharedAsync().WaitAsync(Timeout);

        var exclusive = gate.EnterExclusiveAsync();
        await Task.Delay(ShortWait);
        Assert.False(exclusive.IsCompleted);

        var laterShared = gate.EnterSharedAsync();
        shared.Dispose();

        var exclusiveRelease = await exclusive.WaitAsync(Timeout);
        await Task.Delay(ShortWait);
        Assert.False(laterShared.IsCompleted);

        exclusiveRelease.Dispose();
        using var entered = await laterShared.WaitAsync(Timeout);
        Assert.Equal(1, gate.AvailableSlots);
    }

    [Fact]
    public async Task Release_Twice_ReleasesOnce()
    {
        using var gate = new ProcessGate(1);
        var entered = await gate.EnterSharedAsync().WaitAsync(Timeout);

        entered.Dispose();
        entered.Dispose();

        Assert.Equal(1, gate.AvailableSlots);
    }

    [Fact]
    public async Task Exclusive_Cancelled_ReturnsTakenSlots()
    {
        using var gate = new ProcessGate(2);
        var shared = await gate.EnterSharedAsync().WaitAsync(Timeout);
        using var cancellation = new CancellationTokenSource();

        var exclusive = gate.EnterExclusiveAsync(cancellation.Token);
        await Task.Delay(ShortWait);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => exclusive.WaitAsync(Timeout));
        shared.Dispose();
        Assert.Equal(2, gate.AvailableSlots);

        using var again = await gate.EnterExclusiveAsync().WaitAsync(Timeout);
        Assert.Equal(0, gate.AvailableSlots);
    }
}
