using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace VukinamP.Sources.FileSearch.Index;

/// <summary>
/// Čuva indeks u binarni fajl (<c>search-index.bin</c>), da pri sledećem otvaranju prozora "Search" rezultati budu
/// odmah tu dok se diskovi ponovo čitaju. Format je sirov sadržaj blokova (little-endian, kao Windows na x64 i ARM64):
/// zaglavlje, imena, stavke i redosled po imenu, pa oznaka kraja. Upis ide u privremeni fajl, pa zamena. Čitanje
/// proverava strukturu (roditelj je uvek pre deteta, imena u granicama, redosled je permutacija); oštećen ili stariji
/// fajl se odbacuje, a indeks se pravi iznova.
/// </summary>
public static class FileIndexStore
{
    /// <summary>Verzija formata; drugačija verzija se ne čita.</summary>
    public const int FormatVersion = 1;

    private const string TemporarySuffix = ".tmp";
    private const int BufferSize = 1 << 16;
    private const int HeaderSize = 32;
    private const int EndMarker = 0x21444E45; // "END!"

    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("VKNPSIDX");

    /// <summary>Upisuje indeks (pravi folder ako ne postoji).</summary>
    /// <exception cref="IOException">Upis nije uspeo.</exception>
    public static void Save(FileIndex index, string path)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporary = path + TemporarySuffix;
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
        {
            Span<byte> header = stackalloc byte[HeaderSize];
            Magic.CopyTo(header);
            BinaryPrimitives.WriteInt32LittleEndian(header[8..], FormatVersion);
            BinaryPrimitives.WriteInt32LittleEndian(header[12..], Marshal.SizeOf<FileIndexEntry>());
            BinaryPrimitives.WriteInt64LittleEndian(header[16..], index.CreatedUtc.Ticks);
            BinaryPrimitives.WriteInt32LittleEndian(header[24..], index.Count);
            BinaryPrimitives.WriteInt32LittleEndian(header[28..], index.NameChunkLengths.Length);
            stream.Write(header);

            WriteInt32s(stream, index.NameChunkLengths);
            for (var i = 0; i < index.NameChunkLengths.Length; i++)
            {
                stream.Write(index.NameChunks[i], 0, index.NameChunkLengths[i]);
            }

            var remaining = index.Count;
            foreach (var chunk in index.EntryChunks)
            {
                if (remaining <= 0)
                {
                    break;
                }

                var length = Math.Min(remaining, chunk.Length);
                stream.Write(MemoryMarshal.AsBytes(chunk.AsSpan(0, length)));
                remaining -= length;
            }

            WriteInt32s(stream, index.ByName.AsSpan(0, index.Count));
            Span<byte> end = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(end, EndMarker);
            stream.Write(end);
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>Čita sačuvan indeks; null kad fajla nema ili nije ispravan (<paramref name="problem"/> kaže zašto).</summary>
    public static FileIndex? TryLoad(string path, out string? problem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        problem = null;
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize);
            var index = Read(stream, out problem);
            return index;
        }
        catch (EndOfStreamException)
        {
            problem = "fajl je skraćen";
            return null;
        }
        catch (IOException exception)
        {
            problem = exception.Message;
            return null;
        }
        catch (UnauthorizedAccessException exception)
        {
            problem = exception.Message;
            return null;
        }
    }

    private static FileIndex? Read(Stream stream, out string? problem)
    {
        Span<byte> header = stackalloc byte[HeaderSize];
        stream.ReadExactly(header);
        if (!header[..Magic.Length].SequenceEqual(Magic))
        {
            problem = "nepoznat format";
            return null;
        }

        var version = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
        var entrySize = BinaryPrimitives.ReadInt32LittleEndian(header[12..]);
        var createdTicks = BinaryPrimitives.ReadInt64LittleEndian(header[16..]);
        var count = BinaryPrimitives.ReadInt32LittleEndian(header[24..]);
        var nameChunkCount = BinaryPrimitives.ReadInt32LittleEndian(header[28..]);
        if (version != FormatVersion || entrySize != Marshal.SizeOf<FileIndexEntry>())
        {
            problem = $"verzija {version} nije podržana";
            return null;
        }

        if (count is < 0 or > FileIndexLayout.MaxEntries
            || nameChunkCount is < 0 or > FileIndexLayout.MaxNameChunks
            || createdTicks < DateTime.MinValue.Ticks || createdTicks > DateTime.MaxValue.Ticks)
        {
            problem = "neispravno zaglavlje";
            return null;
        }

        var nameChunkLengths = new int[nameChunkCount];
        ReadInt32s(stream, nameChunkLengths);
        var nameChunks = new byte[nameChunkCount][];
        for (var i = 0; i < nameChunkCount; i++)
        {
            if (nameChunkLengths[i] is < 0 or > FileIndexLayout.NameChunkSize)
            {
                problem = "neispravna dužina bloka imena";
                return null;
            }

            nameChunks[i] = new byte[FileIndexLayout.NameChunkSize];
            stream.ReadExactly(nameChunks[i], 0, nameChunkLengths[i]);
        }

        var entryChunks = new FileIndexEntry[(count + FileIndexLayout.EntryChunkSize - 1) >> FileIndexLayout.EntryChunkShift][];
        var remaining = count;
        for (var i = 0; i < entryChunks.Length; i++)
        {
            entryChunks[i] = new FileIndexEntry[FileIndexLayout.EntryChunkSize];
            var length = Math.Min(remaining, FileIndexLayout.EntryChunkSize);
            stream.ReadExactly(MemoryMarshal.AsBytes(entryChunks[i].AsSpan(0, length)));
            remaining -= length;
        }

        var byName = new int[count];
        ReadInt32s(stream, byName);
        Span<byte> end = stackalloc byte[sizeof(int)];
        stream.ReadExactly(end);
        if (BinaryPrimitives.ReadInt32LittleEndian(end) != EndMarker || stream.ReadByte() >= 0)
        {
            problem = "neispravan kraj fajla";
            return null;
        }

        problem = Validate(entryChunks, nameChunkLengths, count, byName);
        return problem is null
            ? new FileIndex(entryChunks, nameChunks, nameChunkLengths, count, byName, new DateTime(createdTicks, DateTimeKind.Utc), isComplete: true)
            : null;
    }

    private static string? Validate(FileIndexEntry[][] entryChunks, int[] nameChunkLengths, int count, int[] byName)
    {
        for (var id = 0; id < count; id++)
        {
            ref readonly var entry = ref entryChunks[id >> FileIndexLayout.EntryChunkShift][id & FileIndexLayout.EntryChunkMask];
            var isRoot = (entry.Flags & FileIndexFlags.Root) != 0;

            // Roditelj je uvek dodat pre deteta, pa putanja ne može da ide u krug.
            if (entry.Parent >= id || entry.Parent < -1 || isRoot != (entry.Parent == -1))
            {
                return $"neispravan roditelj stavke {id}";
            }

            var chunk = entry.NameOffset >> FileIndexLayout.NameChunkShift;
            var offset = entry.NameOffset & FileIndexLayout.NameChunkMask;
            if (entry.NameOffset < 0 || chunk >= nameChunkLengths.Length || offset + entry.NameLength > nameChunkLengths[chunk])
            {
                return $"neispravno ime stavke {id}";
            }
        }

        var seen = new bool[count];
        foreach (var id in byName)
        {
            if ((uint)id >= (uint)count || seen[id])
            {
                return "neispravan redosled po imenu";
            }

            seen[id] = true;
        }

        return null;
    }

    // Nizovi se pišu sirovo, kao i stavke (Windows je uvek little-endian).
    private static void WriteInt32s(Stream stream, ReadOnlySpan<int> values) => stream.Write(MemoryMarshal.AsBytes(values));

    private static void ReadInt32s(Stream stream, Span<int> values) => stream.ReadExactly(MemoryMarshal.AsBytes(values));
}
