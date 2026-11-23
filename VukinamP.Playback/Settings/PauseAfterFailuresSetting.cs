using VukinamP.Core.Settings;
using VukinamP.Playback.Failures;

namespace VukinamP.Playback.Settings;

/// <summary>Posle koliko neuspelih pesama zaredom plejer pauzira.</summary>
public sealed class PauseAfterFailuresSetting : IntegerSetting
{
    private PauseAfterFailuresSetting()
        : base(
            key: "errors.pauseAfterFailures",
            group: SettingGroups.RepeatAndErrors,
            displayName: "Pause after failures",
            defaultValue: TrackFailureOptions.DefaultConsecutiveFailures,
            min: TrackFailureOptions.MinConsecutiveFailures,
            max: TrackFailureOptions.MaxConsecutiveFailures,
            description: "After this many tracks in a row fail to play, the player pauses and shows a message. 0 turns the rule off: the player just skips.",
            order: 20,
            unit: "tracks")
    {
    }

    public static PauseAfterFailuresSetting Instance { get; } = new();
}
