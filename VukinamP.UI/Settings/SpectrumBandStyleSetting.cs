using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Širina stubića spektra: debeli (19, kao Winamp) ili tanki (jedan piksel).</summary>
public sealed class SpectrumBandStyleSetting : ChoiceSetting<SpectrumBandStyle>
{
    private const int DisplayOrder = 20;

    private SpectrumBandStyleSetting()
        : base(
            key: "visualization.bands",
            group: SettingGroups.Visualization,
            displayName: "Bands",
            defaultValue: SpectrumBandStyle.Thick,
            choices:
            [
                SettingChoice.Of(SpectrumBandStyle.Thick, "Thick bands"),
                SettingChoice.Of(SpectrumBandStyle.Thin, "Thin bands"),
            ],
            description: "Thick bands are the classic 19 bars; thin bands use one bar per pixel column.",
            order: DisplayOrder)
    {
    }

    public static SpectrumBandStyleSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VisualizationSettings.ShowsSpectrum(valueOf);
}
