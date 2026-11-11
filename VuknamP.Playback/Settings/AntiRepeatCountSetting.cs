using VuknamP.Core.Settings;
using VuknamP.Playback.Ordering;

namespace VuknamP.Playback.Settings;

/// <summary>Koliko poslednjih pesama ne sme odmah na početak novog ciklusa (shuffle).</summary>
public sealed class AntiRepeatCountSetting : IntegerSetting
{
    private AntiRepeatCountSetting()
        : base(
            key: "shuffle.antiRepeatCount",
            group: SettingGroups.RepeatAndErrors,
            displayName: "Zaštita od ponavljanja",
            defaultValue: TrackOrderOptions.DefaultAntiRepeatCount,
            min: TrackOrderOptions.MinAntiRepeatCount,
            max: TrackOrderOptions.MaxAntiRepeatCount,
            description: "Poslednjih toliko odsviranih pesama ne može odmah na početak novog ciklusa. 0 isključuje pravilo.",
            order: 10,
            unit: "pesama")
    {
    }

    public static AntiRepeatCountSetting Instance { get; } = new();
}
