using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>Podešavanja strane "Visualization" (displej spektra i osciloskopa u glavnom prozoru, kao u Winampu).</summary>
public static class VisualizationSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        VisualizationModeSetting.Instance,
        SpectrumBandStyleSetting.Instance,
        ShowPeaksSetting.Instance,
        AnalyzerFalloffSetting.Instance,
        PeaksFalloffSetting.Instance,
        VisualizationQualitySetting.Instance,
        VisualizerSetting.Instance,
        VisualizerAutoChangeSetting.Instance,
    ];

    /// <summary>Da li promena utiče na displej vizuelizacije.</summary>
    public static bool Affects(SettingsChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);

        return change.Affects(VisualizationModeSetting.Instance)
            || change.Affects(SpectrumBandStyleSetting.Instance)
            || change.Affects(ShowPeaksSetting.Instance)
            || change.Affects(AnalyzerFalloffSetting.Instance)
            || change.Affects(PeaksFalloffSetting.Instance);
    }

    /// <summary>Sledeći režim posle klika na displej: spektar → osciloskop → isključeno → spektar.</summary>
    public static VisualizationMode Next(VisualizationMode mode) => mode switch
    {
        VisualizationMode.Spectrum => VisualizationMode.Oscilloscope,
        VisualizationMode.Oscilloscope => VisualizationMode.Off,
        _ => VisualizationMode.Spectrum,
    };

    // Izgled spektra nema uticaja dok se ne prikazuje spektar, pa ga dijalog gasi.
    internal static bool ShowsSpectrum(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(VisualizationModeSetting.Instance) is VisualizationMode.Spectrum;
    }
}
