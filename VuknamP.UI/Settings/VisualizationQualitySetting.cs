using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>Detaljnost slike u prozoru "Visualization": manja je mekša i štedi procesor na slabim računarima.</summary>
public sealed class VisualizationQualitySetting : ChoiceSetting<VisualizationQuality>
{
    private const int DisplayOrder = 60;

    private VisualizationQualitySetting()
        : base(
            key: "visualization.windowQuality",
            group: SettingGroups.Visualization,
            displayName: "Visualization window quality",
            defaultValue: VisualizationQuality.Normal,
            choices:
            [
                SettingChoice.Of(VisualizationQuality.Low, "Low (softer, lighter on the processor)"),
                SettingChoice.Of(VisualizationQuality.Normal, "Normal"),
                SettingChoice.Of(VisualizationQuality.High, "High (sharper, uses more processor)"),
            ],
            description: "How detailed the flames in the Visualization window (Ctrl+Shift+K) are.",
            order: DisplayOrder)
    {
    }

    public static VisualizationQualitySetting Instance { get; } = new();
}
