using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Vrhovi iznad stubića spektra koji sporije padaju.</summary>
public sealed class ShowPeaksSetting : BooleanSetting
{
    private const int DisplayOrder = 30;

    private ShowPeaksSetting()
        : base(
            key: "visualization.showPeaks",
            group: SettingGroups.Visualization,
            displayName: "Show peaks",
            defaultValue: true,
            description: "A small line above each bar marks its recent peak and falls more slowly than the bar.",
            order: DisplayOrder)
    {
    }

    public static ShowPeaksSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VisualizationSettings.ShowsSpectrum(valueOf);
}
