using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Player;
using VukinamP.Video.Settings;

namespace VukinamP.UI.VideoWindow;

/// <summary>Čiju sliku prozor "Video" prikazuje: samo lokalni fajl pesme koja svira, je pauzirana ili se otvara.</summary>
public static class VideoTrackPolicy
{
    /// <summary>
    /// Putanja fajla čija slika treba da se dekoduje; <see langword="null"/> kad se slika ne prikazuje: nema pesme,
    /// plejer je zaustavljen, slika je isključena u podešavanjima ili pesma nije lokalni fajl (YouTube keš ima samo
    /// zvuk). Da li fajl zaista ima sliku zna tek čitač.
    /// </summary>
    public static string? GetVideoPath(Track? track, PlayerStatus status, VideoDisplayMode mode)
    {
        if (mode == VideoDisplayMode.Never || status == PlayerStatus.Stopped)
        {
            return null;
        }

        return track?.Location is LocalFileLocation local ? local.Path : null;
    }

    /// <summary>Isti fajl (Windows ne razlikuje velika i mala slova u putanjama).</summary>
    public static bool IsSamePath(string? left, string? right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
