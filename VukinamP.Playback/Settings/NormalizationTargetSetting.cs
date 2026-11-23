using VukinamP.Core.Settings;
using VukinamP.Playback.Normalization;

namespace VukinamP.Playback.Settings;

/// <summary>Cilj normalizacije u LUFS; ima uticaja samo uz uključenu normalizaciju.</summary>
public sealed class NormalizationTargetSetting : IntegerSetting
{
    public const string LoudnessUnit = "LUFS";

    private NormalizationTargetSetting()
        : base(
            key: "sound.normalizationTarget",
            group: SettingGroups.Sound,
            displayName: "Target loudness",
            defaultValue: NormalizationOptions.DefaultTargetLoudness,
            min: NormalizationOptions.MinTargetLoudness,
            max: NormalizationOptions.MaxTargetLoudness,
            description: "Loudness every track is brought to. Closer to zero is louder: −18 is typical, "
                + "streaming services use about −14.",
            order: 20,
            unit: LoudnessUnit)
    {
    }

    public static NormalizationTargetSetting Instance { get; } = new();

    /// <summary>Koristi se samo uz normalizaciju na cilj, pa ga UI inače gasi; vrednost ostaje sačuvana.</summary>
    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(NormalizationEnabledSetting.Instance) is true
            && valueOf(NormalizationModeSetting.Instance) is NormalizationMode.Target;
    }
}
