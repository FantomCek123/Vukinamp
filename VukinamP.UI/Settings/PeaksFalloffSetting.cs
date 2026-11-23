using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Koliko brzo vrhovi spektra padaju (ubrzano, kao da ih vuče težina).</summary>
public sealed class PeaksFalloffSetting : ChoiceSetting<VisualizationFalloff>
{
    private const int DisplayOrder = 50;

    private PeaksFalloffSetting()
        : base(
            key: "visualization.peaksFalloff",
            group: SettingGroups.Visualization,
            displayName: "Peaks falloff",
            defaultValue: VisualizationFalloff.Moderate,
            choices: VisualizationFalloffChoices.All,
            description: "How fast the peaks fall back down to the bars.",
            order: DisplayOrder)
    {
    }

    public static PeaksFalloffSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) =>
        VisualizationSettings.ShowsSpectrum(valueOf) && valueOf(ShowPeaksSetting.Instance) is true;
}
