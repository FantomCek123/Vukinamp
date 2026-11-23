using VukinamP.Core.Settings;
using VukinamP.Playback.Ordering;

namespace VukinamP.Playback.Settings;

/// <summary>Koliko poslednjih pesama ne sme odmah na početak novog ciklusa (shuffle).</summary>
public sealed class AntiRepeatCountSetting : IntegerSetting
{
    private AntiRepeatCountSetting()
        : base(
            key: "shuffle.antiRepeatCount",
            group: SettingGroups.RepeatAndErrors,
            displayName: "Anti-repeat",
            defaultValue: TrackOrderOptions.DefaultAntiRepeatCount,
            min: TrackOrderOptions.MinAntiRepeatCount,
            max: TrackOrderOptions.MaxAntiRepeatCount,
            description: "The last this many played tracks cannot start a new shuffle cycle right away. 0 turns the rule off.",
            order: 10,
            unit: "tracks")
    {
    }

    public static AntiRepeatCountSetting Instance { get; } = new();
}
