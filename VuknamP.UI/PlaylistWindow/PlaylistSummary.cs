using System.Globalization;
using System.Text;
using VuknamP.Core.Tracks;
using VuknamP.UI.MainWindow;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>Zbirni red ispod liste: broj pesama i ukupno trajanje, a uz izbor i broj i trajanje izabranih.</summary>
public static class PlaylistSummary
{
    private const char UnknownMarker = '+';
    private static readonly CompositeFormat AllFormat = CompositeFormat.Parse("Pesama: {0}, {1}");
    private static readonly CompositeFormat SelectedFormat = CompositeFormat.Parse("Izabrano: {0} od {1}, {2} / {3}");

    public static string Format(IReadOnlyList<Track> tracks, IReadOnlyList<Track> selected)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(selected);

        var total = FormatDuration(tracks);
        return selected.Count == 0
            ? string.Format(CultureInfo.CurrentCulture, AllFormat, tracks.Count, total)
            : string.Format(CultureInfo.CurrentCulture, SelectedFormat, selected.Count, tracks.Count, FormatDuration(selected), total);
    }

    /// <summary>Zbir poznatih trajanja; "+" na kraju kad bar jedna pesma nema poznato trajanje.</summary>
    public static string FormatDuration(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        var total = TimeSpan.Zero;
        var hasUnknown = false;
        foreach (var track in tracks)
        {
            if (track.Duration is { } duration)
            {
                total += duration;
            }
            else
            {
                hasUnknown = true;
            }
        }

        var text = new StringBuilder(LcdTime.FormatDuration(total));
        if (hasUnknown)
        {
            text.Append(UnknownMarker);
        }

        return text.ToString();
    }
}
