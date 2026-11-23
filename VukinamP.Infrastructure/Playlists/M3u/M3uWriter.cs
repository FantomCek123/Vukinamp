using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;

namespace VukinamP.Infrastructure.Playlists.M3u;

/// <summary>
/// Piše plejlistu u M3U (UTF-8 bez BOM-a): #EXTM3U, #PLAYLIST sa imenom, pa za svaku pesmu
/// #EXTINF (ako se zna naslov ili trajanje) i red sa lokacijom. Sortirana plejlista ispred svake pesme upiše i njeno
/// mesto u prvobitnom redosledu (<see cref="M3uFormat.AddedPositionPrefix"/>).
/// </summary>
public sealed class M3uWriter
{
    private const char Space = ' ';
    private const char CarriageReturn = '\r';
    private const char LineFeed = '\n';

    private readonly ImmutableArray<IM3uLocationCodec> _codecs;

    public M3uWriter(IEnumerable<IM3uLocationCodec> codecs)
    {
        ArgumentNullException.ThrowIfNull(codecs);

        _codecs = [.. codecs];

        if (_codecs.IsEmpty)
        {
            throw new ArgumentException("Potreban je bar jedan codec.", nameof(codecs));
        }

        if (_codecs.Any(codec => codec is null))
        {
            throw new ArgumentException("Spisak codec-a ne sme da sadrži null.", nameof(codecs));
        }
    }

    /// <summary>Upisuje fajl; lokalne putanje se pišu u odnosu na folder fajla.</summary>
    public async Task WriteFileAsync(string path, Playlist playlist, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(playlist);

        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException($"Putanja '{path}' nije puna.", nameof(path));
        }

        var fullPath = Path.GetFullPath(path);
        var baseDirectory = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException($"Putanja '{path}' nije putanja fajla.", nameof(path));

        // Sadržaj se pravi pre otvaranja fajla, da nepodržana pesma ne ostavi prepolovljen fajl.
        var content = Format(playlist, baseDirectory);
        await File.WriteAllTextAsync(fullPath, content, M3uFormat.WriteEncoding, cancellationToken).ConfigureAwait(false);
    }

    /// <param name="baseDirectory">Puna putanja foldera plejliste, za relativne putanje.</param>
    public async Task WriteAsync(
        TextWriter writer,
        Playlist playlist,
        string baseDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(writer);

        var content = Format(playlist, baseDirectory);
        await writer.WriteAsync(content.AsMemory(), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Ceo sadržaj M3U fajla kao tekst.</summary>
    /// <exception cref="NotSupportedException">Nijedan codec ne ume da upiše lokaciju neke pesme.</exception>
    public string Format(Playlist playlist, string baseDirectory)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

        if (!Path.IsPathFullyQualified(baseDirectory))
        {
            throw new ArgumentException($"Osnovni folder '{baseDirectory}' nije puna putanja.", nameof(baseDirectory));
        }

        var builder = new StringBuilder();
        AppendLine(builder, M3uFormat.Header);
        AppendLine(builder, M3uFormat.PlaylistNamePrefix + RemoveLineBreaks(playlist.Name));

        // Sortirana plejlista pamti i redosled kojim su pesme dodate.
        Dictionary<TrackId, int>? addedPositions = null;
        if (playlist.IsSorted)
        {
            addedPositions = [];
            var original = playlist.OriginalOrder;
            for (var i = 0; i < original.Length; i++)
            {
                addedPositions[original[i]] = i;
            }
        }

        foreach (var track in playlist.Tracks)
        {
            if (addedPositions is not null && addedPositions.TryGetValue(track.Id, out var position))
            {
                AppendLine(builder, string.Create(CultureInfo.InvariantCulture, $"{M3uFormat.AddedPositionPrefix}{position}"));
            }

            if (track.Title.Length > 0 || track.Duration is not null)
            {
                AppendLine(builder, FormatExtInf(track));
            }

            AppendLine(builder, FormatLocation(track.Location, baseDirectory));
        }

        return builder.ToString();
    }

    private string FormatLocation(MediaLocation location, string baseDirectory)
    {
        foreach (var codec in _codecs)
        {
            if (codec.TryFormat(location, baseDirectory, out var entry))
            {
                return entry;
            }
        }

        throw new NotSupportedException($"Lokacija '{location}' ne može da se upiše u M3U.");
    }

    private static string FormatExtInf(Track track)
    {
        // M3U standardno čuva cele sekunde.
        var seconds = track.Duration is { } duration
            ? (long)Math.Round(duration.TotalSeconds, MidpointRounding.AwayFromZero)
            : M3uFormat.UnknownDurationSeconds;

        var displayTitle = track.Artist.Length > 0 && track.Title.Length > 0
            ? track.Artist + M3uFormat.ArtistTitleSeparator + track.Title
            : track.Title;

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{M3uFormat.ExtInfPrefix}{seconds}{M3uFormat.ExtInfTitleSeparator}{RemoveLineBreaks(displayTitle)}");
    }

    // Novi red u naslovu bi pokvario format, pa postaje razmak.
    private static string RemoveLineBreaks(string text) =>
        text.Replace(CarriageReturn, Space).Replace(LineFeed, Space);

    private static void AppendLine(StringBuilder builder, string line) =>
        builder.Append(line).Append(M3uFormat.LineEnding);
}
