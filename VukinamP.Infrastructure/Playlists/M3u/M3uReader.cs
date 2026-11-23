using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;

namespace VukinamP.Infrastructure.Playlists.M3u;

/// <summary>
/// Čita M3U/M3U8 plejliste (UTF-8). Prepoznaje #EXTINF (trajanje i "Izvođač - Naslov"), #PLAYLIST (ime) i
/// <see cref="M3uFormat.AddedPositionPrefix"/> (prvobitni redosled sortirane plejliste); ostale direktive i komentari se preskaču. Redovi koje nijedan codec ne prepozna se prijavljuju, ne prekidaju čitanje.
/// </summary>
public sealed class M3uReader
{
    private const char ByteOrderMark = '﻿';
    private const char QuoteChar = '"';

    private readonly ImmutableArray<IM3uLocationCodec> _codecs;

    public M3uReader(IEnumerable<IM3uLocationCodec> codecs)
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

    /// <summary>Čita fajl; relativne putanje se razrešavaju u odnosu na folder fajla, a ime je iz #PLAYLIST ili ime fajla.</summary>
    public async Task<M3uReadResult> ReadFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException($"Putanja '{path}' nije puna.", nameof(path));
        }

        var fullPath = Path.GetFullPath(path);
        var baseDirectory = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException($"Putanja '{path}' nije putanja fajla.", nameof(path));

        var options = new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.Read,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
        };

        using var reader = new StreamReader(fullPath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, options);
        return await ReadAsync(reader, baseDirectory, Path.GetFileNameWithoutExtension(fullPath), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <param name="baseDirectory">Puna putanja foldera za relativne putanje.</param>
    /// <param name="fallbackName">Ime ako fajl nema #PLAYLIST.</param>
    public async Task<M3uReadResult> ReadAsync(
        TextReader reader,
        string baseDirectory,
        string fallbackName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackName);

        // Bez ove provere bi svaki relativni red tiho bio preskočen.
        if (!Path.IsPathFullyQualified(baseDirectory))
        {
            throw new ArgumentException($"Osnovni folder '{baseDirectory}' nije puna putanja.", nameof(baseDirectory));
        }

        var tracks = new List<Track>();
        var skippedEntries = new List<M3uSkippedEntry>();
        var addedPositions = new List<(int Position, int TrackIndex)>();
        string? name = null;
        ExtInfo? pendingInfo = null;
        int? pendingPosition = null;
        var lineNumber = 0;

        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } rawLine)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lineNumber++;

            var line = rawLine.Trim().TrimStart(ByteOrderMark);
            if (line.Length == 0)
            {
                continue;
            }

            if (line[0] == M3uFormat.CommentPrefix)
            {
                if (line.StartsWith(M3uFormat.ExtInfPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    pendingInfo = ParseExtInf(line[M3uFormat.ExtInfPrefix.Length..]);
                }
                else if (line.StartsWith(M3uFormat.PlaylistNamePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    var value = line[M3uFormat.PlaylistNamePrefix.Length..].Trim();
                    name = value.Length > 0 ? value : name;
                }
                else if (AddedPositionPrefixLength(line) is var prefixLength and > 0)
                {
                    pendingPosition = int.TryParse(
                        line.AsSpan(prefixLength),
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out var position) ? position : null;
                }

                continue;
            }

            // #EXTINF i mesto u prvobitnom redosledu važe samo za prvi sledeći red sa pesmom.
            var info = pendingInfo;
            var addedPosition = pendingPosition;
            pendingInfo = null;
            pendingPosition = null;

            if (TryParseLocation(line, baseDirectory, out var location))
            {
                if (addedPosition is { } position)
                {
                    addedPositions.Add((position, tracks.Count));
                }

                tracks.Add(CreateTrack(location, info));
            }
            else
            {
                skippedEntries.Add(new M3uSkippedEntry(lineNumber, line));
            }
        }

        // Stabilno po mestu: pesme sa istim (ili neispravnim) mestom zadržavaju redosled iz fajla.
        return new M3uReadResult(name ?? fallbackName.Trim(), tracks, skippedEntries)
        {
            AddedOrder = [.. addedPositions.OrderBy(entry => entry.Position).Select(entry => entry.TrackIndex)],
        };
    }

    private bool TryParseLocation(string entry, string baseDirectory, [NotNullWhen(true)] out MediaLocation? location)
    {
        foreach (var codec in _codecs)
        {
            if (codec.TryParse(entry, baseDirectory, out location))
            {
                return true;
            }
        }

        location = null;
        return false;
    }

    private static Track CreateTrack(MediaLocation location, ExtInfo? info) =>
        info is { } value
            ? new Track(location) { Title = value.Title, Artist = value.Artist, Duration = value.Duration }
            : new Track(location);

    /// <summary>Dužina oznake prvobitnog mesta (nove ili stare, iz VuknamP-a) na početku reda; 0 kad je nema.</summary>
    private static int AddedPositionPrefixLength(string line) =>
        line.StartsWith(M3uFormat.AddedPositionPrefix, StringComparison.OrdinalIgnoreCase) ? M3uFormat.AddedPositionPrefix.Length
        : line.StartsWith(M3uFormat.LegacyAddedPositionPrefix, StringComparison.OrdinalIgnoreCase) ? M3uFormat.LegacyAddedPositionPrefix.Length
        : 0;

    /// <summary>Oblik: "trajanje[ atributi],Izvođač - Naslov". Neispravno trajanje poništava ceo red.</summary>
    private static ExtInfo? ParseExtInf(string value)
    {
        var separatorIndex = FindTitleSeparator(value);
        var head = separatorIndex < 0 ? value : value[..separatorIndex];
        var displayTitle = separatorIndex < 0 ? string.Empty : value[(separatorIndex + 1)..].Trim();

        var durationText = head.Trim().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (!double.TryParse(durationText, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            || !double.IsFinite(seconds)
            || seconds > TimeSpan.MaxValue.TotalSeconds)
        {
            return null;
        }

        // -1 (ili bilo koja negativna vrednost) znači nepoznato trajanje.
        TimeSpan? duration = seconds < 0 ? null : TimeSpan.FromSeconds(seconds);
        var (artist, title) = SplitArtistTitle(displayTitle);

        return new ExtInfo(duration, artist, title);
    }

    // Prvi zarez van navodnika: atributi (tvg-name="a,b") smeju da sadrže zarez, a naslov takođe.
    private static int FindTitleSeparator(string value)
    {
        var inQuotes = false;

        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == QuoteChar)
            {
                inQuotes = !inQuotes;
            }
            else if (value[i] == M3uFormat.ExtInfTitleSeparator && !inQuotes)
            {
                return i;
            }
        }

        return -1;
    }

    private static (string Artist, string Title) SplitArtistTitle(string displayTitle)
    {
        var separatorIndex = displayTitle.IndexOf(M3uFormat.ArtistTitleSeparator, StringComparison.Ordinal);
        if (separatorIndex < 0)
        {
            return (string.Empty, displayTitle);
        }

        var artist = displayTitle[..separatorIndex].Trim();
        var title = displayTitle[(separatorIndex + M3uFormat.ArtistTitleSeparator.Length)..].Trim();

        return artist.Length > 0 && title.Length > 0 ? (artist, title) : (string.Empty, displayTitle);
    }

    private readonly record struct ExtInfo(TimeSpan? Duration, string Artist, string Title);
}
