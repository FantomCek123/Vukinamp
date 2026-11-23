using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Senka ispod slova titlova (dole desno).</summary>
public sealed class SubtitleShadowSetting : BooleanSetting
{
    private const int DisplayOrder = 46;

    private SubtitleShadowSetting()
        : base(
            key: "subtitles.shadow",
            group: SettingGroups.Subtitles,
            displayName: "Add a shadow",
            defaultValue: false,
            description: "A soft shadow below and right of the letters.",
            order: DisplayOrder)
    {
    }

    public static SubtitleShadowSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => SubtitleSettings.AreShown(valueOf);
}