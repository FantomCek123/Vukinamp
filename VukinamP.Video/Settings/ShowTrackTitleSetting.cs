using VukinamP.Core.Settings;

namespace VukinamP.Video.Settings;

/// <summary>Naziv pesme na slici nekoliko sekundi kad pesma krene (OSD).</summary>
public sealed class ShowTrackTitleSetting : BooleanSetting
{
    private const int DisplayOrder = 80;

    private ShowTrackTitleSetting()
        : base(
            key: "video.showTitle",
            group: SettingGroups.Video,
            displayName: "Show the track title when a track starts",
            defaultValue: true,
            description: "Shows \"Artist - Title\" over the picture for a few seconds when a track starts, in the "
                + "window and in full screen.",
            order: DisplayOrder)
    {
    }

    public static ShowTrackTitleSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => VideoSettings.IsVideoShown(valueOf);
}
