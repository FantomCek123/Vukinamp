using Microsoft.Extensions.Time.Testing;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.Playback.Transitions;
using VukinamP.Tests.Settings;
using VukinamP.UI.Power;
using VukinamP.UI.Settings;

namespace VukinamP.Tests.UI.Power;

public sealed class SleepPreventionTests : IAsyncDisposable
{
    private readonly SettingsService _settings = new(new SettingsCatalog(UiSettings.All), new FakeSettingsStore(), new FakeTimeProvider());
    private readonly RecordingPlayer _player = new(Snapshot(PlayerStatus.Stopped));
    private readonly RecordingExecutionState _executionState = new();

    public ValueTask DisposeAsync() => _settings.DisposeAsync();

    [Theory]
    [InlineData(PlayerStatus.Playing, true, true)]
    [InlineData(PlayerStatus.Loading, true, true)]
    [InlineData(PlayerStatus.Paused, true, false)]
    [InlineData(PlayerStatus.Stopped, true, false)]
    [InlineData(PlayerStatus.Playing, false, false)]
    public void ShouldKeepAwake_OnlyWhilePlayingAndEnabled(PlayerStatus status, bool isEnabled, bool expected) =>
        Assert.Equal(expected, SleepPrevention.ShouldKeepAwake(status, isEnabled));

    [Fact]
    public void Playing_KeepsAwake_PauseReleases()
    {
        using var prevention = new SleepPrevention(_player, _settings, _executionState);
        Assert.Empty(_executionState.Calls);

        _player.SetSnapshot(Snapshot(PlayerStatus.Playing));
        _player.SetSnapshot(Snapshot(PlayerStatus.Playing));
        Assert.Equal([true], _executionState.Calls);
        Assert.True(prevention.IsKeepingAwake);

        _player.SetSnapshot(Snapshot(PlayerStatus.Paused));
        Assert.Equal([true, false], _executionState.Calls);
    }

    [Fact]
    public void TurningSettingOff_WhilePlaying_Releases_AndOnAgainKeepsAwake()
    {
        using var prevention = new SleepPrevention(_player, _settings, _executionState);
        _player.SetSnapshot(Snapshot(PlayerStatus.Playing));

        _settings.Set(PreventSleepSetting.Instance, false);
        Assert.False(prevention.IsKeepingAwake);

        _settings.Set(PreventSleepSetting.Instance, true);
        Assert.Equal([true, false, true], _executionState.Calls);
    }

    [Fact]
    public void Dispose_ReleasesAndStopsListening()
    {
        var prevention = new SleepPrevention(_player, _settings, _executionState);
        _player.SetSnapshot(Snapshot(PlayerStatus.Playing));

        prevention.Dispose();
        _player.SetSnapshot(Snapshot(PlayerStatus.Playing));
        prevention.Dispose();

        Assert.Equal([true, false], _executionState.Calls);
        Assert.Equal(0, _player.StateChangedSubscribers);
    }

    [Fact]
    public void StartedWhilePlaying_KeepsAwakeAtOnce()
    {
        _player.SetSnapshot(Snapshot(PlayerStatus.Playing));

        using var prevention = new SleepPrevention(_player, _settings, _executionState);

        Assert.Equal([true], _executionState.Calls);
    }

    [Fact]
    public void Setting_IsOnByDefault_InWindowsGroup()
    {
        Assert.True(PreventSleepSetting.Instance.DefaultValue);
        Assert.Equal(SettingGroups.Windows, PreventSleepSetting.Instance.Group);
    }

    [Fact]
    public void WindowsExecutionState_CanBeSetAndCleared()
    {
        WindowsExecutionState.Instance.SetKeepSystemAwake(true);
        WindowsExecutionState.Instance.SetKeepSystemAwake(false);
    }

    private static PlayerSnapshot Snapshot(PlayerStatus status) => new()
    {
        Status = status,
        Queue = PlayQueue.Empty,
        Playlists = PlaylistSet.Empty,
        Transition = new TransitionSnapshot(TimeSpan.Zero, TimeSpan.FromHours(1), false, false, []),
    };

    private sealed class RecordingExecutionState : IExecutionState
    {
        public List<bool> Calls { get; } = [];

        public void SetKeepSystemAwake(bool keepAwake) => Calls.Add(keepAwake);
    }
}
