using System.Globalization;
using System.Text;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.UI.MainWindow;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>Tekst pesme u listi i u natpisu: "Izvođač - Naslov", a bez izvođača samo naslov (ili ime iz lokacije).</summary>
public static class TrackRowText
{
    private const string ArtistSeparator = " - ";
    private const string LabelSeparator = ". ";
    private const string QueueOpen = " [";
    private const string QueueClose = "]";
    private const string ConnectingMark = " [↓ …]";
    private const string DownloadingOpen = " [↓ ";
    private const string DownloadingClose = "]";
    private const string ConnectingTitle = "Connecting to YouTube… ";
    private const double Percent = 100;

    private static readonly CompositeFormat DownloadingTitleFormat = CompositeFormat.Parse("Downloading {0}%: {1}");

    /// <summary>Naziv pesme: izvođač i naslov kad su oba poznata, inače naslov za prikaz.</summary>
    public static string GetName(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);

        return track.Artist.Length > 0 && track.Title.Length > 0
            ? track.Artist + ArtistSeparator + track.Title
            : track.DisplayTitle;
    }

    /// <summary>Red u listi: redni broj (od 1) i naziv.</summary>
    public static string GetLabel(int index, Track track) =>
        (index + 1).ToString(CultureInfo.CurrentCulture) + LabelSeparator + GetName(track);

    /// <summary>Oznaka mesta u queue-u iza naziva, kao u Winampu: "3. Naziv [1]".</summary>
    public static string AppendQueuePosition(string label, int position) =>
        label + QueueOpen + position.ToString(CultureInfo.CurrentCulture) + QueueClose;

    /// <summary>
    /// Oznaka skidanja iza naziva (YouTube): "[↓ 45%]" dok se skida, "[↓ …]" dok yt-dlp čita podatke o videu; inače
    /// bez oznake (skinuta pesma i lokalni fajl izgledaju isto, a neskinuta je bleđa, vidi <see cref="IsDimmed"/>).
    /// </summary>
    public static string AppendDownloadState(string label, MediaDownloadState state) => state.Phase switch
    {
        MediaDownloadPhase.Connecting => label + ConnectingMark,
        MediaDownloadPhase.Downloading => label + DownloadingOpen + FormatPercent(state.Progress) + DownloadingClose,
        _ => label,
    };

    /// <summary>Pesma koja još nije skinuta se crta bleđe, da se vidi šta je već u kešu.</summary>
    public static bool IsDimmed(MediaDownloadState state) => state.Phase == MediaDownloadPhase.NotDownloaded;

    /// <summary>
    /// Natpis glavnog prozora dok se pesma priprema: "Connecting to YouTube… Naziv" ili "Downloading 45%: Naziv";
    /// null kad se pesma ne skida.
    /// </summary>
    public static string? GetLoadingTitle(string name, MediaDownloadState state)
    {
        ArgumentNullException.ThrowIfNull(name);

        return state.Phase switch
        {
            MediaDownloadPhase.Connecting => ConnectingTitle + name,
            MediaDownloadPhase.Downloading => string.Format(CultureInfo.CurrentCulture, DownloadingTitleFormat, FormatPercent(state.Progress).TrimEnd('%'), name),
            _ => null,
        };
    }

    /// <summary>Trajanje za desnu kolonu; prazno kad nije poznato.</summary>
    public static string GetDuration(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);

        return track.Duration is { } duration ? LcdTime.FormatDuration(duration) : string.Empty;
    }

    private static string FormatPercent(double? progress) =>
        ((int)Math.Floor((progress ?? 0) * Percent)).ToString(CultureInfo.CurrentCulture) + "%";
}
