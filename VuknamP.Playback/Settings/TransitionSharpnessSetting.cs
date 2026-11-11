using VuknamP.Core.Settings;
using VuknamP.Playback.Transitions;

namespace VuknamP.Playback.Settings;

/// <summary>Naglost prelaza između plejlisti.</summary>
public sealed class TransitionSharpnessSetting : IntegerSetting
{
    private TransitionSharpnessSetting()
        : base(
            key: "transition.sharpness",
            group: SettingGroups.Transition,
            displayName: "Naglost prelaza",
            defaultValue: TransitionCurveOptions.DefaultSharpness,
            min: TransitionCurveOptions.MinSharpness,
            max: TransitionCurveOptions.MaxSharpness,
            description: "Niska: plejliste se dugo preklapaju. Visoka: jedna dominira skoro do granice, pa prelaz brzo prođe.",
            order: 20)
    {
    }

    public static TransitionSharpnessSetting Instance { get; } = new();
}
