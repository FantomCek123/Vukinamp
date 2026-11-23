using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Šta pokazuje displej vizuelizacije u glavnom prozoru; klik na displej ide redom kroz izbore.</summary>
public sealed class VisualizationModeSetting : ChoiceSetting<VisualizationMode>
{
    private const int DisplayOrder = 10;

    private VisualizationModeSetting()
        : base(
            key: "visualization.mode",
            group: SettingGroups.Visualization,
            displayName: "Visualization",
            defaultValue: VisualizationMode.Spectrum,
            choices:
            [
                SettingChoice.Of(VisualizationMode.Spectrum, "Spectrum analyzer"),
                SettingChoice.Of(VisualizationMode.Oscilloscope, "Oscilloscope"),
                SettingChoice.Of(VisualizationMode.Off, "Off"),
            ],
            description: "What the small display in the main window shows. Clicking the display switches between them.",
            order: DisplayOrder)
    {
    }

    public static VisualizationModeSetting Instance { get; } = new();
}
