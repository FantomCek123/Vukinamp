using VuknamP.Core.Settings;
using VuknamP.Playback.Normalization;

namespace VuknamP.Playback.Settings;

/// <summary>Cilj normalizacije u LUFS; ima uticaja samo uz uključenu normalizaciju.</summary>
public sealed class NormalizationTargetSetting : IntegerSetting
{
    public const string LoudnessUnit = "LUFS";

    private NormalizationTargetSetting()
        : base(
            key: "sound.normalizationTarget",
            group: SettingGroups.Sound,
            displayName: "Cilj glasnoće",
            defaultValue: NormalizationOptions.DefaultTargetLoudness,
            min: NormalizationOptions.MinTargetLoudness,
            max: NormalizationOptions.MaxTargetLoudness,
            description: "Glasnoća na koju se dovodi svaka pesma. Broj bliži nuli je glasnije: −18 je uobičajeno, "
                + "a striming servisi koriste oko −14.",
            order: 20,
            unit: LoudnessUnit)
    {
    }

    public static NormalizationTargetSetting Instance { get; } = new();

    /// <summary>Bez normalizacije se ne koristi, pa ga UI gasi; vrednost ostaje sačuvana.</summary>
    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(NormalizationEnabledSetting.Instance) is true;
    }
}
