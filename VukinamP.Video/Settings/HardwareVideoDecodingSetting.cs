using VukinamP.Core.Settings;

namespace VukinamP.Video.Settings;

/// <summary>Dekodovanje slike na grafičkoj karti; ima uticaja samo dok se slika prikazuje.</summary>
public sealed class HardwareVideoDecodingSetting : BooleanSetting
{
    private const int DisplayOrder = 20;

    private HardwareVideoDecodingSetting()
        : base(
            key: "video.hardwareDecoding",
            group: SettingGroups.Video,
            displayName: "Hardware video decoding",
            defaultValue: true,
            description: "Decodes the picture on the graphics card when it can, which saves processor time. "
                + "Turn it off if the picture shows errors or stays black.",
            order: DisplayOrder)
    {
    }

    public static HardwareVideoDecodingSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
