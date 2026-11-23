using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Izbori brzine padanja, zajednički za stubiće i vrhove. Odvojeni od <see cref="VisualizationSettings"/>, jer bi
/// inače konstruktor podešavanja pokrenuo statički spisak koji to isto podešavanje još nema.
/// </summary>
internal static class VisualizationFalloffChoices
{
    public static IReadOnlyList<SettingChoice> All { get; } =
    [
        SettingChoice.Of(VisualizationFalloff.Slower, "Slower"),
        SettingChoice.Of(VisualizationFalloff.Slow, "Slow"),
        SettingChoice.Of(VisualizationFalloff.Moderate, "Moderate"),
        SettingChoice.Of(VisualizationFalloff.Fast, "Fast"),
        SettingChoice.Of(VisualizationFalloff.Faster, "Faster"),
    ];
}
