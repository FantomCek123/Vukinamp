using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>Da li i koliko često prozor "Visualization" sam menja vizualizator (kao Winamp vizualizacije).</summary>
public sealed class VisualizerAutoChangeSetting : ChoiceSetting<VisualizerAutoChange>
{
    private const int DisplayOrder = 80;

    private VisualizerAutoChangeSetting()
        : base(
            key: "visualization.autoChange",
            group: SettingGroups.Visualization,
            displayName: "Change visualizer automatically",
            defaultValue: VisualizerAutoChange.Every30Seconds,
            choices:
            [
                SettingChoice.Of(VisualizerAutoChange.Off, "Off"),
                SettingChoice.Of(VisualizerAutoChange.Every15Seconds, "Every 15 seconds"),
                SettingChoice.Of(VisualizerAutoChange.Every30Seconds, "Every 30 seconds"),
                SettingChoice.Of(VisualizerAutoChange.EveryMinute, "Every minute"),
            ],
            description: "The Visualization window switches to a random other visualizer, blending into it. "
                + "Space and Backspace in the window switch by hand.",
            order: DisplayOrder)
    {
    }

    public static VisualizerAutoChangeSetting Instance { get; } = new();

    /// <summary>Vreme do promene; null kad se ne menja sam.</summary>
    public static TimeSpan? ToInterval(VisualizerAutoChange value) => value switch
    {
        VisualizerAutoChange.Every15Seconds => TimeSpan.FromSeconds(15),
        VisualizerAutoChange.Every30Seconds => TimeSpan.FromSeconds(30),
        VisualizerAutoChange.EveryMinute => TimeSpan.FromMinutes(1),
        _ => null,
    };
}
