using VukinamP.Core.Settings;
using VukinamP.Playback.Transitions;

namespace VukinamP.Playback.Settings;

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
            displayName: "Transition length",
            defaultValue: TransitionSchedule.DefaultDuration,
            min: MinDuration,
            max: MaxDuration,
            increment: DurationIncrement,
            description: "Playing time over which the weight moves from the first to the last playlist.",
            order: 10)
    {
    }

    public static TransitionDurationSetting Instance { get; } = new();
}
