using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>Font titlova (iz instaliranih).</summary>
public sealed class SubtitleFontSetting : FontFamilySetting
{
    private const int DisplayOrder = 20;

    public SubtitleFontSetting(Func<IReadOnlyList<string>>? listFamilies = null)
        : base(
            key: "subtitles.font",
            group: SettingGroups.Subtitles,
            displayName: "Font",
            description: "The font of the subtitles.",
            order: DisplayOrder,
            listFamilies: listFamilies)
    {
    }

    public static SubtitleFontSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf) => SubtitleSettings.AreShown(valueOf);
}
