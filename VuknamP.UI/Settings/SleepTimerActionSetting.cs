using VuknamP.Core.Settings;
using VuknamP.UI.SleepTimer;

namespace VuknamP.UI.Settings;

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
                SettingChoice.Of(SleepTimerAction.Exit, "Exit VuknamP"),
            ],
            description: "After a set time the volume fades out over a few seconds, then VuknamP pauses or closes. "
                + "With \"After current track\" the track plays to its end, then VuknamP stops or closes.",
            order: DisplayOrder)
    {
    }

    public static SleepTimerActionSetting Instance { get; } = new();
}
