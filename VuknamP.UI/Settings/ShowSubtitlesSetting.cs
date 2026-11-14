using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>Da li se titlovi vide (menja se i iz menija prozora "Video").</summary>
public sealed class ShowSubtitlesSetting : BooleanSetting
{
    private const int DisplayOrder = 10;

    private ShowSubtitlesSetting()
        : base(
            key: "subtitles.show",
            group: SettingGroups.Subtitles,
            displayName: "Show subtitles",
            defaultValue: true,
            description: "Subtitles with the same name as the video in its folder (film.srt, film.vtt, film.en.srt) "
                + "load by themselves. Others: \"Subtitles > Load subtitles…\" in the Video menu, or drop the file on "
                + "the picture.",
            order: DisplayOrder)
    {
    }

    public static ShowSubtitlesSetting Instance { get; } = new();
}
