using VukinamP.Core.Settings;
using VukinamP.Playback.TrackTransitions;

namespace VukinamP.Playback.Settings;

/// <summary>Prelaz između pesama: crossfade ili gapless.</summary>
public sealed class TrackTransitionModeSetting : ChoiceSetting<TrackTransitionMode>
{
    private TrackTransitionModeSetting()
        : base(
            key: "sound.trackTransition",
            group: SettingGroups.Sound,
            displayName: "Track transition",
            defaultValue: TrackTransitionOptions.DefaultMode,
            choices:
            [
                SettingChoice.Of(TrackTransitionMode.Crossfade, "Crossfade"),
                SettingChoice.Of(TrackTransitionMode.Gapless, "Gapless"),
            ],
            description: "Crossfade blends the end of a track into the start of the next; gapless joins them with no overlap and no silence.",
            order: 40)
    {
    }

    public static TrackTransitionModeSetting Instance { get; } = new();
}
