using VuknamP.Core.Settings;
using VuknamP.Playback.Normalization;

namespace VuknamP.Playback.Settings;

/// <summary>Uključuje normalizaciju glasnoće.</summary>
public sealed class NormalizationEnabledSetting : BooleanSetting
{
    private NormalizationEnabledSetting()
        : base(
            key: "sound.normalization",
            group: SettingGroups.Sound,
            displayName: "Volume normalization",
            defaultValue: NormalizationOptions.DefaultIsEnabled,
            description: "Every track is brought to the same loudness, so quiet and loud tracks sound equally loud. "
                + "Loudness is measured ahead of time and remembered for each file.",
            order: 10)
    {
    }

    public static NormalizationEnabledSetting Instance { get; } = new();
}
