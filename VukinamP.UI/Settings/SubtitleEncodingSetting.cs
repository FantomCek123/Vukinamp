using VukinamP.Core.Settings;
using VukinamP.Video.Subtitles;

namespace VukinamP.UI.Settings;

/// <summary>Kodna strana titlova bez oznake (BOM); "Auto" pogađa između UTF-8, latinice i ćirilice.</summary>
public sealed class SubtitleEncodingSetting : ChoiceSetting<SubtitleEncoding>
{
    private const int DisplayOrder = 16;

    private SubtitleEncodingSetting()
        : base(
            key: "subtitles.encoding",
            group: SettingGroups.Subtitles,
            displayName: "Default encoding",
            defaultValue: SubtitleEncoding.Auto,
            choices:
            [
                SettingChoice.Of(SubtitleEncoding.Auto, "Auto (UTF-8, Windows-1250 or Windows-1251)"),
                SettingChoice.Of(SubtitleEncoding.Utf8, "UTF-8"),
                SettingChoice.Of(SubtitleEncoding.CentralEuropean, "Windows-1250 (Central European: čćšđž)"),
                SettingChoice.Of(SubtitleEncoding.Cyrillic, "Windows-1251 (Cyrillic)"),
                SettingChoice.Of(SubtitleEncoding.Western, "Windows-1252 (Western)"),
            ],
            description: "How subtitle files without an encoding mark are read. Change it when the letters look wrong; "
                + "the subtitles of the playing video load again.",
            order: DisplayOrder)
    {
    }

    public static SubtitleEncodingSetting Instance { get; } = new();
}