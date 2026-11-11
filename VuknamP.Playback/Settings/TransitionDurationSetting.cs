using VuknamP.Core.Settings;
using VuknamP.Playback.Transitions;

namespace VuknamP.Playback.Settings;

/// <summary>Trajanje tranzicije od prve do poslednje plejliste.</summary>
public sealed class TransitionDurationSetting : DurationSetting
{
    public static readonly TimeSpan MinDuration = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);
    public static readonly TimeSpan DurationIncrement = TimeSpan.FromMinutes(1);

    private TransitionDurationSetting()
        : base(
            key: "transition.duration",
            group: SettingGroups.Transition,
            displayName: "Trajanje tranzicije",
            defaultValue: TransitionSchedule.DefaultDuration,
            min: MinDuration,
            max: MaxDuration,
            increment: DurationIncrement,
            description: "Za koliko vremena sviranja težina prelazi sa prve do poslednje plejliste.",
            order: 10)
    {
    }

    public static TransitionDurationSetting Instance { get; } = new();
}
