using VukinamP.Core.Settings;
using VukinamP.WinampVis;

namespace VukinamP.UI.Settings;

/// <summary>
/// Winamp vizualizacioni dodatak koji se pokreće (Winamp: Visualization > Select plug-in): ime fajla iz foldera
/// Plugins instaliranog Winampa (npr. vis_milk2.dll). Spisak su dodaci nađeni na računaru.
/// </summary>
public sealed class VisualizationPluginSetting : DynamicChoiceSetting
{
    public const string NotFoundSuffix = " (not found)";

    private const int DisplayOrder = 60;

    private readonly Func<IReadOnlyList<WinampVisPlugin>> _listPlugins;

    public VisualizationPluginSetting(Func<IReadOnlyList<WinampVisPlugin>>? listPlugins = null)
        : base(
            key: "visualization.plugin",
            group: SettingGroups.Visualization,
            displayName: "Visualization plug-in",
            defaultValue: WinampVisPlugins.DefaultFileName,
            description: "The Winamp visualization plug-in started with Ctrl+Shift+K (MilkDrop, AVS, G-Force...). "
                + "The plug-ins come from the Winamp installed on this computer.",
            order: DisplayOrder)
    {
        _listPlugins = listPlugins ?? (() => WinampVisPlugins.Find(WinampVisPlugins.FindWinampDirectory()));
    }

    public static VisualizationPluginSetting Instance { get; } = new();

    public override IReadOnlyList<SettingChoice> GetChoices(string currentValue)
    {
        ArgumentNullException.ThrowIfNull(currentValue);

        var plugins = _listPlugins();
        var choices = plugins.Select(plugin => SettingChoice.Of(plugin.FileName, plugin.Name)).ToList();
        if (currentValue.Length > 0 && !plugins.Any(plugin => string.Equals(plugin.FileName, currentValue, StringComparison.OrdinalIgnoreCase)))
        {
            choices.Insert(0, SettingChoice.Of(currentValue, WinampVisPlugins.GetName(currentValue) + NotFoundSuffix));
        }

        return choices;
    }
}
