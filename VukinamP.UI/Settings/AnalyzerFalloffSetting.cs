using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Koliko brzo stubići spektra padaju.</summary>
public sealed class AnalyzerFalloffSetting : ChoiceSetting<VisualizationFalloff>
{
    private const int DisplayOrder = 40;

    private AnalyzerFalloffSetting()
        : base(
            key: "visualization.analyzerFalloff",
            group: SettingGroups.Visualization,
            displayName: "Analyzer falloff",
            defaultValue: VisualizationFalloff.Moderate,
            choices: VisualizationFalloffChoices.All,
            description: "How fast the bars fall when the sound gets quieter.",
            order: DisplayOrder)
    {
    }

    public static AnalyzerFalloffSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VisualizationSettings.ShowsSpectrum(valueOf);
}
