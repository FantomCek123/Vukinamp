using VuknamP.Core.Settings;
using VuknamP.Playback.Transitions;

namespace VuknamP.Playback.Settings;

/// <summary>Tip krive tranzicije.</summary>
public sealed class TransitionCurveSetting : ChoiceSetting<TransitionCurveKind>
{
    private TransitionCurveSetting()
        : base(
            key: "transition.curveType",
            group: SettingGroups.Transition,
            displayName: "Tip krive",
            defaultValue: TransitionCurveKind.Cosine,
            choices: [SettingChoice.Of(TransitionCurveKind.Cosine, "Kosinus (glatki prelaz)")],
            description: "Oblik po kome težina prelazi sa jedne plejliste na sledeću.",
            order: 30)
    {
    }

    public static TransitionCurveSetting Instance { get; } = new();
}
