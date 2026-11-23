using VukinamP.Core.Settings;
using VukinamP.Playback.TrackTransitions;

namespace VukinamP.Playback.Settings;

/// <summary>Dužina crossfade-a; ima uticaja samo uz <see cref="TrackTransitionMode.Crossfade"/>.</summary>
public sealed class CrossfadeDurationSetting : DurationSetting
{
    public static readonly TimeSpan DurationIncrement = TimeSpan.FromSeconds(1);

    private CrossfadeDurationSetting()
        : base(
            key: "sound.crossfadeDuration",
            group: SettingGroups.Sound,
            displayName: "Crossfade length",
            defaultValue: TrackTransitionOptions.DefaultCrossfadeDuration,
            min: TrackTransitionOptions.MinCrossfadeDuration,
            max: TrackTransitionOptions.MaxCrossfadeDuration,
            increment: DurationIncrement,
            description: "How long two tracks overlap. For short tracks it lasts at most half of the track.",
            order: 50)
    {
    }

    public static CrossfadeDurationSetting Instance { get; } = new();

    /// <summary>Uz gapless se ne koristi, pa ga UI gasi; vrednost ostaje sačuvana.</summary>
    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(TrackTransitionModeSetting.Instance) is TrackTransitionMode.Crossfade;
    }
}
