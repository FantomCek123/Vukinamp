using VuknamP.Core.Settings;
using VuknamP.UI.Visualization;

namespace VuknamP.UI.Settings;

/// <summary>Vizualizator sa kojim se prozor "Visualization" otvara; pamti se ručni izbor (meni, Space, Backspace).</summary>
public sealed class VisualizerSetting : ChoiceSetting<VisualizerKind>
{
    private const int DisplayOrder = 70;

    private VisualizerSetting()
        : base(
            key: "visualization.visualizer",
            group: SettingGroups.Visualization,
            displayName: "Visualizer",
            defaultValue: VisualizerKind.SmokeAndLightning,
            choices: [.. VisualizerPresets.All.Select(preset => SettingChoice.Of(preset.Kind, preset.Name))],
            description: "The visualizer shown in the Visualization window (Ctrl+Shift+K).",
            order: DisplayOrder)
    {
    }

    public static VisualizerSetting Instance { get; } = new();
}
