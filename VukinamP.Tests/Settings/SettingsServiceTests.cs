using Microsoft.Extensions.Time.Testing;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using static VukinamP.Tests.Settings.TestSettings;

namespace VukinamP.Tests.Settings;

public sealed class SettingsServiceTests
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1);

    private readonly FakeTimeProvider _time = new();
    private readonly FakeSettingsStore _store = new();

    private SettingsService CreateService() => new(CreateCatalog(), _store, _time, SaveDelay);

    private static SettingsLoadResult Stored(params (string Key, object Value)[] values) =>
        new(values.ToDictionary(v => v.Key, v => v.Value), SettingsLoadSource.Main, []);

    [Fact]
    public async Task BeforeLoad_AllSettingsAreDefault()
    {
        await using var service = CreateService();

        Assert.Equal(TestCount.DefaultCount, service.GetValue(Count));
        Assert.Equal(TestDelay.DefaultDelay, service.GetValue(Delay));
        Assert.Equal(TestMode.Alpha, service.GetValue(Mode));
        Assert.False(service.GetValue(Flag));
    }

    [Fact]
    public async Task Load_AppliesStoredValues_AndLeavesOthersDefault()
    {
        _store.LoadResult = Stored(("test.count", 8), ("test.mode", TestMode.Beta));
        await using var service = CreateService();

        await service.LoadAsync();

        Assert.Equal(8, service.GetValue(Count));
        Assert.Equal(TestMode.Beta, service.GetValue(Mode));
        Assert.Equal(TestDelay.DefaultDelay, service.GetValue(Delay));
    }

    [Fact]
    public async Task Load_InvalidStoredValue_FallsBackToDefault()
    {
        _store.LoadResult = Stored(("test.count", 99), ("test.mode", TestMode.Gamma), ("test.flag", true));
        await using var service = CreateService();

        await service.LoadAsync();

        Assert.Equal(TestCount.DefaultCount, service.GetValue(Count));
        Assert.Equal(TestMode.Alpha, service.GetValue(Mode));
        Assert.True(service.GetValue(Flag));
    }

    [Fact]
    public async Task Load_DoesNotWrite()
    {
        _store.LoadResult = Stored(("test.count", 8));
        await using var service = CreateService();

        await service.LoadAsync();
        _time.Advance(SaveDelay * 3);

        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task Load_DifferingValues_RaisesChangedOnce()
    {
        _store.LoadResult = Stored(("test.count", 8));
        await using var service = CreateService();
        var events = new List<SettingsChangedEventArgs>();
        service.Changed += (_, args) => events.Add(args);

        await service.LoadAsync();

        var args = Assert.Single(events);
        var change = Assert.Single(args.Changes);
        Assert.Equal("test.count", change.Definition.Key);
        Assert.Equal(TestCount.DefaultCount, change.OldValue);
        Assert.Equal(8, change.NewValue);
    }

    [Fact]
    public async Task Set_ValidValue_ChangesValueAndRaisesChanged()
    {
        await using var service = CreateService();
        var events = new List<SettingsChangedEventArgs>();
        service.Changed += (_, args) => events.Add(args);

        var result = service.Set(Count, 9);

        Assert.True(result.Succeeded);
        Assert.Equal(9, service.GetValue(Count));
        Assert.Equal(9, service.GetValueObject(Count));
        var change = Assert.Single(Assert.Single(events).Changes);
        Assert.Equal(TestCount.DefaultCount, change.OldValue);
        Assert.Equal(9, change.NewValue);
        Assert.True(events[0].Affects(Count));
        Assert.False(events[0].Affects(Delay));
    }

    [Fact]
    public async Task Set_SameValue_IsNotAChange()
    {
        await using var service = CreateService();
        var raised = 0;
        service.Changed += (_, _) => raised++;

        var result = service.Set(Count, TestCount.DefaultCount);
        _time.Advance(SaveDelay * 3);

        Assert.True(result.Succeeded);
        Assert.Equal(0, raised);
        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task Set_InvalidValue_ReturnsErrorAndKeepsValue()
    {
        await using var service = CreateService();
        var raised = 0;
        service.Changed += (_, _) => raised++;

        var result = service.Set(Count, TestCount.Maximum + 1);

        Assert.False(result.Succeeded);
        var error = Assert.Single(result.Errors);
        Assert.Same(Count, error.Definition);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        Assert.Equal(TestCount.DefaultCount, service.GetValue(Count));
        Assert.Equal(0, raised);
    }

    [Fact]
    public async Task Apply_OneInvalid_AppliesNothing()
    {
        await using var service = CreateService();
        var raised = 0;
        service.Changed += (_, _) => raised++;

        var result = service.Apply(
        [
            SettingAssignment.Create(Count, 9),
            SettingAssignment.Create(Delay, TimeSpan.FromSeconds(1)),
        ]);

        Assert.False(result.Succeeded);
        Assert.Equal(Delay.Key, Assert.Single(result.Errors).Definition.Key);
        Assert.Equal(TestCount.DefaultCount, service.GetValue(Count));
        Assert.Equal(0, raised);
    }

    [Fact]
    public async Task Apply_Batch_RaisesSingleChangedWithOnlyRealChanges()
    {
        await using var service = CreateService();
        var events = new List<SettingsChangedEventArgs>();
        service.Changed += (_, args) => events.Add(args);

        var result = service.Apply(
        [
            SettingAssignment.Create(Count, 9),
            SettingAssignment.Create(Mode, TestMode.Beta),
            SettingAssignment.Create(Flag, false),
        ]);

        Assert.True(result.Succeeded);
        var args = Assert.Single(events);
        Assert.Equal(["test.count", "test.mode"], args.Changes.Select(c => c.Definition.Key).Order());
    }

    [Fact]
    public async Task Apply_SameSettingTwice_LastWins()
    {
        await using var service = CreateService();

        service.Apply([SettingAssignment.Create(Count, 2), SettingAssignment.Create(Count, 3)]);

        Assert.Equal(3, service.GetValue(Count));
    }

    [Fact]
    public async Task Apply_DefinitionNotInCatalog_Throws()
    {
        await using var service = CreateService();
        var foreign = new KeyedFlag("foreign.setting");

        Assert.Throws<ArgumentException>(() => service.Set(foreign, true));
        Assert.Throws<ArgumentException>(() => service.GetValue(foreign));
    }

    [Fact]
    public async Task Apply_WrongValueType_IsReportedAsError()
    {
        await using var service = CreateService();

        var result = service.Apply([new SettingAssignment(Count, "devet")]);

        Assert.False(result.Succeeded);
        Assert.Equal(TestCount.DefaultCount, service.GetValue(Count));
    }

    [Fact]
    public async Task Changed_ThrowingHandler_DoesNotBlockOthersOrUndoChange()
    {
        await using var service = CreateService();
        var secondCalled = false;
        service.Changed += (_, _) => throw new InvalidOperationException("slušalac");
        service.Changed += (_, _) => secondCalled = true;

        var result = service.Set(Count, 9);

        Assert.True(result.Succeeded);
        Assert.True(secondCalled);
        Assert.Equal(9, service.GetValue(Count));
    }

    [Fact]
    public async Task Reset_ReturnsSettingToDefault()
    {
        await using var service = CreateService();
        service.Set(Count, 9);
        service.Set(Mode, TestMode.Beta);

        service.Reset(Count);

        Assert.Equal(TestCount.DefaultCount, service.GetValue(Count));
        Assert.Equal(TestMode.Beta, service.GetValue(Mode));
    }

    [Fact]
    public async Task ResetAll_ReturnsEverythingToDefault_WithSingleNotification()
    {
        await using var service = CreateService();
        service.Set(Count, 9);
        service.Set(Mode, TestMode.Beta);
        service.Set(Flag, true);
        var events = new List<SettingsChangedEventArgs>();
        service.Changed += (_, args) => events.Add(args);

        service.ResetAll();

        Assert.Equal(TestCount.DefaultCount, service.GetValue(Count));
        Assert.Equal(TestMode.Alpha, service.GetValue(Mode));
        Assert.False(service.GetValue(Flag));
        Assert.Equal(3, Assert.Single(events).Changes.Length);
    }

    [Fact]
    public async Task Save_IsDebounced_AndWritesLatestValues()
    {
        await using var service = CreateService();

        service.Set(Count, 6);
        _time.Advance(SaveDelay * 0.6);
        service.Set(Count, 7);
        _time.Advance(SaveDelay * 0.6);

        Assert.Empty(_store.Saved);

        _time.Advance(SaveDelay * 0.5);

        var saved = Assert.Single(_store.Saved);
        Assert.Equal(7, saved["test.count"]);
        Assert.Equal(TestMode.Alpha, saved["test.mode"]);
        Assert.Equal(4, saved.Count);
    }

    [Fact]
    public async Task Save_WithoutChangesSinceLastSave_DoesNotWriteAgain()
    {
        await using var service = CreateService();
        service.Set(Count, 6);
        _time.Advance(SaveDelay);

        _time.Advance(SaveDelay * 5);

        Assert.Single(_store.Saved);
    }

    [Fact]
    public async Task SaveAsync_FlushesImmediately_ThenReportsNothingToSave()
    {
        await using var service = CreateService();
        service.Set(Count, 6);

        var first = await service.SaveAsync();
        var second = await service.SaveAsync();

        Assert.True(first);
        Assert.False(second);
        Assert.Single(_store.Saved);
    }

    [Fact]
    public async Task SaveAsync_Failure_Propagates_AndKeepsChangePending()
    {
        await using var service = CreateService();
        service.Set(Count, 6);
        _store.FailingSaves = 1;

        await Assert.ThrowsAsync<IOException>(() => service.SaveAsync());
        var retried = await service.SaveAsync();

        Assert.True(retried);
        Assert.Equal(6, Assert.Single(_store.Saved)["test.count"]);
    }

    [Fact]
    public async Task Save_TimerFailure_IsRetriedAfterRetryDelay()
    {
        await using var service = CreateService();
        service.Set(Count, 6);
        _store.FailingSaves = 1;

        _time.Advance(SaveDelay);
        Assert.Equal(1, _store.SaveAttempts);
        Assert.Empty(_store.Saved);

        _time.Advance(SettingsService.RetryDelay);

        Assert.Equal(2, _store.SaveAttempts);
        Assert.Equal(6, Assert.Single(_store.Saved)["test.count"]);
    }

    [Fact]
    public async Task Dispose_WritesPendingChanges()
    {
        var service = CreateService();
        service.Set(Count, 6);

        await service.DisposeAsync();

        Assert.Equal(6, Assert.Single(_store.Saved)["test.count"]);
    }

    [Fact]
    public async Task Dispose_WithoutChanges_DoesNotWrite()
    {
        var service = CreateService();

        await service.DisposeAsync();

        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task Dispose_SaveFailure_DoesNotThrow()
    {
        var service = CreateService();
        service.Set(Count, 6);
        _store.FailingSaves = 1;

        await service.DisposeAsync();

        Assert.Equal(1, _store.SaveAttempts);
    }

    [Fact]
    public async Task Apply_AfterDispose_Throws()
    {
        var service = CreateService();
        await service.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => service.Set(Count, 6));
    }

    [Fact]
    public async Task Dispose_TwiceIsHarmless()
    {
        var service = CreateService();
        service.Set(Count, 6);

        await service.DisposeAsync();
        await service.DisposeAsync();

        Assert.Single(_store.Saved);
    }

    [Fact]
    public async Task Get_IsSafeFromManyThreadsWhileValuesChange()
    {
        await using var service = CreateService();

        var writer = Task.Run(() =>
        {
            for (var i = 0; i < 500; i++)
            {
                service.Set(Count, i % (TestCount.Maximum + 1));
            }
        });
        var readers = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < 2000; i++)
            {
                var value = service.GetValue(Count);
                Assert.InRange(value, TestCount.Minimum, TestCount.Maximum);
            }
        }));

        await Task.WhenAll(readers.Append(writer));
    }

    [Fact]
    public void Constructor_NegativeSaveDelay_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SettingsService(CreateCatalog(), _store, _time, TimeSpan.FromSeconds(-1)));
    }
}
