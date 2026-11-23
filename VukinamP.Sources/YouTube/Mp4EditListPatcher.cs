using System.Buffers.Binary;
using System.Text;

namespace VukinamP.Sources.YouTube;

/// <summary>
/// Uklanja edit listu (<c>moov/trak/edts</c>) iz skinutog YouTube m4a fajla. YouTube u deo pesama upisuje edit listu
/// koja preskače početno kašnjenje enkodera (npr. 1600 uzoraka, ~36 ms), a Media Foundation kod fragmentisanog MP4
/// (DASH) sa edit listom odmah javlja kraj toka: fajl se otvori, trajanje je tačno, ali ne da nijedan uzorak, pa
/// plejer pesmu preskoči. Okvir se samo preimenuje u <c>free</c> (koji svi čitači preskaču): menjaju se 4 bajta, a
/// veličine i pozicije ostaju iste. Posledica je samo ~36 ms tišine enkodera na početku pesme.
/// </summary>
public static class Mp4EditListPatcher
{
    private const int HeaderSize = 8;
    private const int LargeHeaderSize = 16;
    private const int LargeSizeMarker = 1;
    private const int ToEndMarker = 0;

    /// <summary>Najveći <c>moov</c> koji se čita (kod YouTube audio fajla ima nekoliko KB).</summary>
    public const int MaxMovieBoxSize = 4 * 1024 * 1024;

    private static readonly byte[] MovieType = Encoding.ASCII.GetBytes("moov");
    private static readonly byte[] TrackType = Encoding.ASCII.GetBytes("trak");
    private static readonly byte[] EditType = Encoding.ASCII.GetBytes("edts");
    private static readonly byte[] FreeType = Encoding.ASCII.GetBytes("free");

    /// <summary>
    /// Preimenuje edit liste u fajlu; vraća koliko ih je bilo. Fajl bez edit liste, neispravan ili zaključan fajl se ne
    /// menja (vraća 0); greška diska je <see cref="IOException"/>.
    /// </summary>
    public static int Patch(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Prvo samo čitanje: fajl bez edit liste (i onaj koji upravo svira) se ne otvara za upis.
        var edits = FindEditBoxes(path);
        if (edits.Count == 0)
        {
            return 0;
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
        foreach (var offset in edits)
        {
            stream.Position = offset + 4;
            stream.Write(FreeType);
        }

        return edits.Count;
    }

    /// <summary>Pozicije okvira <c>edts</c> u fajlu (prazno kad ih nema ili fajl nije MP4).</summary>
    public static IReadOnlyList<long> FindEditBoxes(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (FindMovieBox(stream) is not { } movie)
        {
            return [];
        }

        var buffer = new byte[movie.Size];
        stream.Position = movie.Offset;
        stream.ReadExactly(buffer);

        var offsets = new List<long>();
        foreach (var (trackStart, trackEnd) in Children(buffer, HeaderSize, buffer.Length, TrackType))
        {
            foreach (var (editStart, _) in Children(buffer, trackStart, trackEnd, EditType))
            {
                offsets.Add(movie.Offset + editStart);
            }
        }

        return offsets;
    }

    // Pozicija i veličina okvira "moov" među okvirima najvišeg nivoa (pre prvog fragmenta, kod YouTube-a na početku).
    private static (long Offset, int Size)? FindMovieBox(FileStream stream)
    {
        Span<byte> header = stackalloc byte[LargeHeaderSize];
        long offset = 0;
        while (offset + HeaderSize <= stream.Length)
        {
            stream.Position = offset;
            stream.ReadExactly(header[..HeaderSize]);
            long size = BinaryPrimitives.ReadUInt32BigEndian(header);
            if (size == LargeSizeMarker)
            {
                stream.ReadExactly(header[HeaderSize..LargeHeaderSize]);
                size = (long)BinaryPrimitives.ReadUInt64BigEndian(header[HeaderSize..]);
            }
            else if (size == ToEndMarker)
            {
                size = stream.Length - offset;
            }

            if (size < HeaderSize || offset + size > stream.Length)
            {
                return null;
            }

            if (header.Slice(4, 4).SequenceEqual(MovieType))
            {
                return size <= MaxMovieBoxSize ? (offset, (int)size) : null;
            }

            offset += size;
        }

        return null;
    }

    // Deca okvira između start i end koja su zadatog tipa: početak okvira i njegov kraj (za decu tog okvira, posle zaglavlja).
    private static List<(int Start, int End)> Children(byte[] buffer, int start, int end, byte[] type)
    {
        var found = new List<(int, int)>();
        var offset = start;
        while (offset + HeaderSize <= end)
        {
            var size = (long)BinaryPrimitives.ReadUInt32BigEndian(buffer.AsSpan(offset));
            if (size < HeaderSize || offset + size > end)
            {
                break;
            }

            if (buffer.AsSpan(offset + 4, 4).SequenceEqual(type))
            {
                // Za "trak" se vraća deo sa decom (posle zaglavlja), a za traženi list sam početak okvira.
                found.Add(type == TrackType ? (offset + HeaderSize, offset + (int)size) : (offset, offset + (int)size));
            }

            offset += (int)size;
        }

        return found;
    }
}
