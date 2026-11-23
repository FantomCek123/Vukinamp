namespace VukinamP.Infrastructure.Session;

/// <summary>Podrazumevani skup codec-a za lokacije pesama u sesiji.</summary>
public static class SessionLocationCodecs
{
    public static IReadOnlyList<ISessionLocationCodec> CreateDefault() =>
    [
        new LocalFileSessionCodec(),
        new YouTubeSessionCodec(),
    ];
}
