using System.Globalization;
using VuknamP.Core.Tracks;
using VuknamP.UI.MainWindow;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>Tekst pesme u listi i u natpisu: "Izvođač - Naslov", a bez izvođača samo naslov (ili ime iz lokacije).</summary>
public static class TrackRowText
{
    private const string ArtistSeparator = " - ";
    private const string LabelSeparator = ". ";
    private const string QueueOpen = " [";
    private const string QueueClose = "]";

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

    /// <summary>Trajanje za desnu kolonu; prazno kad nije poznato.</summary>
    public static string GetDuration(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);

        return track.Duration is { } duration ? LcdTime.FormatDuration(duration) : string.Empty;
    }
}
