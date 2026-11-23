using System.Globalization;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;

namespace VukinamP.Playback.Playlists;

/// <summary>
/// Pravila sortiranja plejliste (odluka korisnika posle koraka 31): sortiranje odmah trajno menja redosled. Tekst se
/// poredi po pravilima jezika, bez razlike velikih i malih slova i sa brojevima po vrednosti ("2" pre "10"), kao u
/// Exploreru. Sortiranje je stabilno: pesme sa istim ključem zadržavaju međusobni redosled.
/// </summary>
public static class PlaylistSorting
{
    /// <summary>Plejlista u novom redosledu (ista instanca kad se redosled ne menja).</summary>
    /// <param name="random">Izvor slučajnosti za <see cref="PlaylistSortOrder.Random"/>.</param>
    /// <param name="culture">Pravila poređenja teksta (obično jezik Windowsa).</param>
    public static Playlist Apply(Playlist playlist, PlaylistSortOrder order, Random random, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(culture);

        if (order == PlaylistSortOrder.Original)
        {
            return playlist.RestoreOriginalOrder();
        }

        var tracks = playlist.Tracks;
        var text = StringComparer.Create(culture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
        IReadOnlyList<Track> ordered = order switch
        {
            PlaylistSortOrder.Title => [.. tracks.OrderBy(track => track.DisplayTitle, text)],
            PlaylistSortOrder.Artist => [.. tracks
                .OrderBy(track => track.Artist.Length == 0)
                .ThenBy(track => track.Artist, text)
                .ThenBy(track => track.DisplayTitle, text)],
            PlaylistSortOrder.FileName => [.. tracks.OrderBy(GetFileName, text)],
            PlaylistSortOrder.Path => [.. tracks.OrderBy(GetPath, text)],
            PlaylistSortOrder.Duration => [.. tracks
                .OrderBy(track => track.Duration is null)
                .ThenBy(track => track.Duration ?? TimeSpan.Zero)],
            PlaylistSortOrder.Reverse => [.. Enumerable.Reverse(tracks)],
            PlaylistSortOrder.Random => Shuffle(tracks, random),
            _ => throw new ArgumentOutOfRangeException(nameof(order), order, "Nepoznat način sortiranja."),
        };

        return playlist.Reorder(ordered);
    }

    private static string GetFileName(Track track) =>
        track.Location is LocalFileLocation file ? System.IO.Path.GetFileName(file.Path) : track.DisplayTitle;

    private static string GetPath(Track track) => track.Location switch
    {
        LocalFileLocation file => file.Path,
        YouTubeLocation video => video.WatchUrl.AbsoluteUri,
        _ => track.Location.ToString(),
    };

    // Fisher–Yates: svaki redosled je jednako verovatan.
    private static Track[] Shuffle(IReadOnlyList<Track> tracks, Random random)
    {
        Track[] result = [.. tracks];
        random.Shuffle(result);
        return result;
    }
}
