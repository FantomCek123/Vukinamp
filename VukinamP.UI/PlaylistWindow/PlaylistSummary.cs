using System.Globalization;
using VukinamP.Core.Tracks;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Vreme plejliste ispod liste, kao u Winampu: koliko je plejliste odslušano do trenutnog mesta i koliko traje cela,
/// npr. <c>00:12:34/01:00:00</c>. Pesme čije trajanje još nije poznato (metapodaci se čitaju u pozadini) računaju se kao 0.
/// </summary>
public static class PlaylistSummary
{
    private const string Separator = "/";
    private const int SecondsPerMinute = 60;
    private const int MinutesPerHour = 60;
    private const string TwoDigits = "00";

    /// <summary>
    /// "proteklo/ukupno": proteklo je zbir trajanja pesama pre trenutne i položaj u njoj; kad trenutna pesma nije u
    /// ovoj plejlisti (<paramref name="currentIndex"/> &lt; 0), proteklo je 0.
    /// </summary>
    public static string FormatProgress(IReadOnlyList<Track> tracks, int currentIndex, TimeSpan position)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        var total = TimeSpan.Zero;
        var elapsed = TimeSpan.Zero;
        for (var i = 0; i < tracks.Count; i++)
        {
            var duration = tracks[i].Duration ?? TimeSpan.Zero;
            total += duration;

            if (i < currentIndex)
            {
                elapsed += duration;
            }
            else if (i == currentIndex)
            {
                var clamped = position < TimeSpan.Zero ? TimeSpan.Zero : position;
                elapsed += tracks[i].Duration is { } known && clamped > known ? known : clamped;
            }
        }

        return FormatClock(elapsed) + Separator + FormatClock(total);
    }

    /// <summary>Uvek sati, minuti i sekunde (HH:MM:SS); sati mogu biti i više od 99. Delovi sekunde se seku.</summary>
    public static string FormatClock(TimeSpan value)
    {
        var seconds = Math.Max(0, (long)Math.Floor(value.TotalSeconds));
        var hours = seconds / (SecondsPerMinute * MinutesPerHour);
        var minutes = seconds / SecondsPerMinute % MinutesPerHour;
        return string.Join(
            ':',
            hours.ToString(TwoDigits, CultureInfo.InvariantCulture),
            minutes.ToString(TwoDigits, CultureInfo.InvariantCulture),
            (seconds % SecondsPerMinute).ToString(TwoDigits, CultureInfo.InvariantCulture));
    }
}
