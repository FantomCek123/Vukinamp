using VuknamP.Core.Settings;

namespace VuknamP.Playback.Settings;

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
            displayName: "Korak premotavanja",
            defaultValue: DefaultStep,
            min: MinStep,
            max: MaxStep,
            increment: StepIncrement,
            description: "Za koliko strelice levo i desno premotavaju pesmu unazad i unapred.",
            order: 10)
    {
    }

    public static SeekStepSetting Instance { get; } = new();
}
