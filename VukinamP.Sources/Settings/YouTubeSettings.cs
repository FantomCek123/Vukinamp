using VukinamP.Core.Settings;
using VukinamP.Sources.YouTube;

namespace VukinamP.Sources.Settings;

/// <summary>Podešavanja YouTube izvora; composition root ih dodaje u katalog.</summary>
public static class YouTubeSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        YouTubeCacheSizeSetting.Instance,
        YouTubePlaylistLinkSetting.Instance,
    ];

    /// <summary>Najveća veličina YouTube keša u bajtovima.</summary>
    public static long GetYouTubeCacheLimit(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return settings.GetValue(YouTubeCacheSizeSetting.Instance) * YouTubeCacheSizeSetting.BytesPerMegabyte;
    }

    /// <summary>Šta dodaje link videa otvorenog iz plejliste.</summary>
    public static YouTubePlaylistLinkMode GetYouTubePlaylistLinkMode(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return settings.GetValue(YouTubePlaylistLinkSetting.Instance);
    }
}
