using VuknamP.Core.Settings;
using VuknamP.Playback.TrackTransitions;

namespace VuknamP.Playback.Settings;

/// <summary>Dužina crossfade-a; ima uticaja samo uz <see cref="TrackTransitionMode.Crossfade"/>.</summary>
public sealed class CrossfadeDurationSetting : DurationSetting
{
    public static readonly TimeSpan DurationIncrement = TimeSpan.FromSeconds(1);

    private CrossfadeDurationSetting()
        : base(
            key: "sound.crossfadeDuration",
            group: SettingGroups.Sound,
            displayName: "Dužina crossfade-a",
            defaultValue: TrackTransitionOptions.DefaultCrossfadeDuration,
            min: TrackTransitionOptions.MinCrossfadeDuration,
            max: TrackTransitionOptions.MaxCrossfadeDuration,
            increment: DurationIncrement,
            description: "Koliko traje pretapanje dve pesme. Kod kratkih pesama traje najviše pola pesme.",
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
