using VukinamP.Core.Settings;
using VukinamP.Sources.YouTube;

namespace VukinamP.Sources.Settings;

/// <summary>Link videa otvorenog iz plejliste: dodaje celu plejlistu ili samo taj video.</summary>
public sealed class YouTubePlaylistLinkSetting : ChoiceSetting<YouTubePlaylistLinkMode>
{
    private YouTubePlaylistLinkSetting()
        : base(
            key: "youtube.playlistLink",
            group: SettingGroups.YouTube,
            displayName: "Playlist links",
            defaultValue: YouTubePlaylistLinkMode.WholePlaylist,
            choices:
            [
                SettingChoice.Of(YouTubePlaylistLinkMode.WholePlaylist, "Add the whole playlist"),
                SettingChoice.Of(YouTubePlaylistLinkMode.VideoOnly, "Add only the video"),
            ],
            description: "What to add when a link points to a video inside a playlist. A link to the playlist itself always adds the whole playlist.",
            order: 20)
    {
    }

    public static YouTubePlaylistLinkSetting Instance { get; } = new();
}
