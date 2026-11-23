namespace VukinamP.Infrastructure.Playlists.M3u;

/// <summary>Podrazumevani skup codec-a za M3U.</summary>
public static class M3uLocationCodecs
{
    /// <summary>Redosled je bitan: lokalni codec prihvata skoro svaki red, pa ide poslednji.</summary>
    public static IReadOnlyList<IM3uLocationCodec> CreateDefault() =>
    [
        new YouTubeM3uCodec(),
        new LocalFileM3uCodec(),
    ];
}
