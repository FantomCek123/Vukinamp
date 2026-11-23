using VukinamP.Core.Settings;
using VukinamP.Playback.Normalization;

namespace VukinamP.Playback.Settings;

/// <summary>Najveće pojačanje tihe pesme u dB; ima uticaja samo uz uključenu normalizaciju.</summary>
public sealed class NormalizationMaxBoostSetting : IntegerSetting
{
    public const string DecibelUnit = "dB";

    private NormalizationMaxBoostSetting()
        : base(
            key: "sound.normalizationMaxBoost",
            group: SettingGroups.Sound,
            displayName: "Maximum boost",
            defaultValue: NormalizationOptions.DefaultMaxBoost,
            min: NormalizationOptions.LowestMaxBoost,
            max: NormalizationOptions.HighestMaxBoost,
            description: "How much a quiet track can be boosted at most. The boost never lifts the track's peak above −1 dBFS.",
            order: 30,
            unit: DecibelUnit)
    {
    }

    public static NormalizationMaxBoostSetting Instance { get; } = new();

    /// <summary>Bez normalizacije se ne koristi, pa ga UI gasi; vrednost ostaje sačuvana.</summary>
    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(NormalizationEnabledSetting.Instance) is true;
    }
}
