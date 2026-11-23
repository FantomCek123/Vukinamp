using VukinamP.Core.Settings;
using VukinamP.Playback.Player;
using VukinamP.UI.Settings;

namespace VukinamP.UI.Power;

/// <summary>
/// Dok muzika svira (ili se pesma otvara), računar ne ide u spavanje, ako je to uključeno u podešavanjima
/// (<see cref="PreventSleepSetting"/>). U pauzi, kad plejer stoji i posle gašenja Windows radi po svojim podešavanjima.
/// </summary>
/// <remarks>
/// Zahtev Windowsu važi za nit koja ga postavi, pa sve ide na UI niti: obaveštenja plejera stižu tamo, a podešavanja
/// menja UI. Windows se poziva samo kad se odluka promeni.
/// </remarks>
public sealed class SleepPrevention : IDisposable
{
    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly IExecutionState _executionState;
    private bool _isKeepingAwake;
    private bool _isDisposed;

    public SleepPrevention(IPlayer player, ISettings settings, IExecutionState executionState)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(executionState);

        _player = player;
        _settings = settings;
        _executionState = executionState;
        _player.StateChanged += OnStateChanged;
        _settings.Changed += OnSettingsChanged;
        Update();
    }

    /// <summary>Da li je zahtev da računar ne spava trenutno postavljen.</summary>
    public bool IsKeepingAwake => _isKeepingAwake;

    /// <summary>Da li plejer u ovom stanju čuva računar budnim.</summary>
    public static bool ShouldKeepAwake(PlayerStatus status, bool isEnabled) =>
        isEnabled && status is PlayerStatus.Playing or PlayerStatus.Loading;

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _player.StateChanged -= OnStateChanged;
        _settings.Changed -= OnSettingsChanged;
        Set(false);
    }

    private void OnStateChanged(object? sender, EventArgs e) => Update();

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (e.Affects(PreventSleepSetting.Instance))
        {
            Update();
        }
    }

    private void Update()
    {
        if (!_isDisposed)
        {
            Set(ShouldKeepAwake(_player.Snapshot.Status, _settings.GetValue(PreventSleepSetting.Instance)));
        }
    }

    private void Set(bool keepAwake)
    {
        if (keepAwake == _isKeepingAwake)
        {
            return;
        }

        _isKeepingAwake = keepAwake;
        _executionState.SetKeepSystemAwake(keepAwake);
    }
}
