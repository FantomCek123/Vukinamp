using VukinamP.Core.Settings;
using VukinamP.UI.SleepTimer;

namespace VukinamP.UI.Settings;

/// <summary>
/// Šta sleep timer radi kad istekne: plejer ostaje pauziran ili se program zatvara. Bira se i u meniju "Sleep timer",
/// a važi i za timer koji je već uključen (čita se u trenutku isteka).
/// </summary>
public sealed class SleepTimerActionSetting : ChoiceSetting<SleepTimerAction>
{
    private const int DisplayOrder = 40;

    private SleepTimerActionSetting()
        : base(
            key: "player.sleepTimerAction",
            group: SettingGroups.Player,
            displayName: "When the sleep timer ends",
            defaultValue: SleepTimerAction.Pause,
            choices:
            [
                SettingChoice.Of(SleepTimerAction.Pause, "Pause"),
                SettingChoice.Of(SleepTimerAction.Exit, "Exit VukinamP"),
            ],
            description: "After a set time the volume fades out over a few seconds, then VukinamP pauses or closes. "
                + "With \"After current track\" the track plays to its end, then VukinamP stops or closes.",
            order: DisplayOrder)
    {
    }

    public static SleepTimerActionSetting Instance { get; } = new();
}
