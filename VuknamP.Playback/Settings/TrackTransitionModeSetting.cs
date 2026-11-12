using VuknamP.Core.Settings;
using VuknamP.Playback.TrackTransitions;

namespace VuknamP.Playback.Settings;

/// <summary>Prelaz između pesama: crossfade ili gapless.</summary>
public sealed class TrackTransitionModeSetting : ChoiceSetting<TrackTransitionMode>
{
    private TrackTransitionModeSetting()
        : base(
            key: "sound.trackTransition",
            group: SettingGroups.Sound,
            displayName: "Prelaz između pesama",
            defaultValue: TrackTransitionOptions.DefaultMode,
            choices:
            [
                SettingChoice.Of(TrackTransitionMode.Crossfade, "Crossfade (pretapanje)"),
                SettingChoice.Of(TrackTransitionMode.Gapless, "Gapless (bez pauze)"),
            ],
            description: "Crossfade stapa kraj pesme sa početkom sledeće; gapless ih nastavlja bez preklapanja i bez pauze.",
            order: 40)
    {
    }

    public static TrackTransitionModeSetting Instance { get; } = new();
}
