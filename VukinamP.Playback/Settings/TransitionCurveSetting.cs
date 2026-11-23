using VukinamP.Core.Settings;
using VukinamP.Playback.Transitions;

namespace VukinamP.Playback.Settings;

/// <summary>Tip krive tranzicije.</summary>
public sealed class TransitionCurveSetting : ChoiceSetting<TransitionCurveKind>
{
    private TransitionCurveSetting()
        : base(
            key: "transition.curveType",
            group: SettingGroups.Transition,
            displayName: "Curve type",
            defaultValue: TransitionCurveKind.Cosine,
            choices: [SettingChoice.Of(TransitionCurveKind.Cosine, "Cosine (smooth)")],
            description: "Shape of the weight shift from one playlist to the next.",
            order: 30)
    {
    }

    public static TransitionCurveSetting Instance { get; } = new();
}
