using VukinamP.Core.Settings;
using VukinamP.Playback.Transitions;

namespace VukinamP.Playback.Settings;

/// <summary>Naglost prelaza između plejlisti.</summary>
public sealed class TransitionSharpnessSetting : IntegerSetting
{
    private TransitionSharpnessSetting()
        : base(
            key: "transition.sharpness",
            group: SettingGroups.Transition,
            displayName: "Transition sharpness",
            defaultValue: TransitionCurveOptions.DefaultSharpness,
            min: TransitionCurveOptions.MinSharpness,
            max: TransitionCurveOptions.MaxSharpness,
            description: "Low: playlists overlap for a long time. High: one dominates almost to the boundary, then the change is quick.",
            order: 20)
    {
    }

    public static TransitionSharpnessSetting Instance { get; } = new();
}
