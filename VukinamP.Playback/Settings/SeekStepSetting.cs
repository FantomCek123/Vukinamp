using VukinamP.Core.Settings;

namespace VukinamP.Playback.Settings;

/// <summary>Za koliko strelice levo i desno premotavaju pesmu.</summary>
public sealed class SeekStepSetting : DurationSetting
{
    public static readonly TimeSpan MinStep = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan MaxStep = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan DefaultStep = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan StepIncrement = TimeSpan.FromSeconds(1);

    private SeekStepSetting()
        : base(
            key: "player.seekStep",
            group: SettingGroups.Player,
            displayName: "Seek step",
            defaultValue: DefaultStep,
            min: MinStep,
            max: MaxStep,
            increment: StepIncrement,
            description: "How far the Left and Right arrow keys seek backward and forward.",
            order: 10)
    {
    }

    public static SeekStepSetting Instance { get; } = new();
}
