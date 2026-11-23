using VukinamP.Core.Settings;
using VukinamP.Playback.Normalization;

namespace VukinamP.Playback.Settings;

/// <summary>Uključuje normalizaciju glasnoće.</summary>
public sealed class NormalizationEnabledSetting : BooleanSetting
{
    private NormalizationEnabledSetting()
        : base(
            key: "sound.normalization",
            group: SettingGroups.Sound,
            displayName: "Volume normalization",
            defaultValue: NormalizationOptions.DefaultIsEnabled,
            description: "Smooths the loudness between tracks: the next track is turned up or down inside VukinamP "
                + "(not your amplifier), so there is no sudden jump. The correction follows the volume slider: at the "
                + "top of the slider every track plays at its full level and at the bottom all are silent, so you never "
                + "lose volume range. Loudness is measured ahead of time and remembered for each file.",
            order: 10)
    {
    }

    public static NormalizationEnabledSetting Instance { get; } = new();
}
