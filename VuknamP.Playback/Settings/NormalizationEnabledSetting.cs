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
            displayName: "Normalizacija glasnoće",
            defaultValue: NormalizationOptions.DefaultIsEnabled,
            description: "Svaka pesma se dovodi na istu glasnoću, pa tihe i glasne pesme zvuče podjednako glasno. "
                + "Glasnoća se meri unapred i pamti za svaki fajl.",
            order: 10)
    {
    }

    public static NormalizationEnabledSetting Instance { get; } = new();
}
