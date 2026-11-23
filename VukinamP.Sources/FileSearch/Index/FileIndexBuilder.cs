using System.Buffers;
using System.Text.Unicode;

namespace VukinamP.Sources.FileSearch.Index;

/// <summary>
/// Gradi indeks dok se diskovi čitaju: stavke se samo dodaju, a <see cref="Publish"/> daje nepromenljiv snimak (i
/// usred čitanja, da se rezultati vide dok indeks raste). Redosled po imenu (folderi pre fajlova, kao u Everything-u)
/// se ne računa ispočetka: nove stavke se poređaju i spoje sa već poređanim. Nije bezbedan za više niti: gradi ga
/// jedna nit, a snimke čitaju ostale.
/// </summary>
public sealed class FileIndexBuilder
{
    private const int MaxUtf8BytesPerChar = 3;
    private const char DriveSeparator = ':';

    private readonly List<FileIndexEntry[]> _entryChunks = [];
    private readonly List<byte[]> _nameChunks = [];
    private readonly List<int> _nameChunkLengths = [];
    private int _namePosition;
    private int[] _sorted = [];

    /// <summary>Broj dodatih stavki.</summary>
    public int Count { get; private set; }

    /// <summary>
    /// Dodaje koren: disk ("C:\" postaje "C:", kao u Everything-u) ili folder (cela putanja, bez kose crte na kraju).
    /// </summary>
    public int AddRoot(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var name = path.TrimEnd(FileIndexLayout.PathSeparator, '/');
        if (name.Length == 0)
        {
            name = path;
        }

        var id = AddEntry(-1, name, FileIndexFlags.Root | FileIndexFlags.Folder, size: -1, modified: 0);
        if (id < 0)
        {
            throw new ArgumentException($"Koren '{path}' ne može da se doda u indeks.", nameof(path));
        }

        return id;
    }

    /// <summary>
    /// Dodaje fajl ili folder u folder <paramref name="parent"/>; vraća broj stavke, ili −1 kad ime ne može da se
    /// zapamti (neispravan UTF-16, npr. usamljen surogat; takav fajl se preskače).
    /// </summary>
    public int Add(int parent, ReadOnlySpan<char> name, bool isFolder, long size, DateTimeOffset modifiedUtc)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(parent);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(parent, Count);

        return AddEntry(parent, name, isFolder ? FileIndexFlags.Folder : FileIndexFlags.None, isFolder ? -1 : size, ToSeconds(modifiedUtc));
    }

    /// <summary>Nepromenljiv snimak svega dodatog do sada.</summary>
    /// <param name="createdUtc">Vreme snimka.</param>
    /// <param name="isComplete">Da li je čitanje diskova završeno.</param>
    public FileIndex Publish(DateTime createdUtc, bool isComplete)
    {
        var known = _sorted.Length;
        if (Count > known)
        {
            var fresh = new int[Count - known];
            for (var i = 0; i < fresh.Length; i++)
            {
                fresh[i] = known + i;
            }

            Comparison<int> comparison = CompareIds;
            Array.Sort(fresh, comparison);
            _sorted = Merge(_sorted, fresh, comparison);
        }

        var lengths = new int[_nameChunks.Count];
        for (var i = 0; i < lengths.Length; i++)
        {
            lengths[i] = i < _nameChunkLengths.Count ? _nameChunkLengths[i] : _namePosition;
        }

        return new FileIndex([.. _entryChunks], [.. _nameChunks], lengths, Count, _sorted, createdUtc, isComplete);
    }

    internal static uint ToSeconds(DateTimeOffset value)
    {
        var seconds = value.ToUnixTimeSeconds();
        return seconds <= 0 ? 0 : seconds >= uint.MaxValue ? uint.MaxValue : (uint)seconds;
    }

    private int AddEntry(int parent, ReadOnlySpan<char> name, FileIndexFlags flags, long size, uint modified)
    {
        if (Count >= FileIndexLayout.MaxEntries)
        {
            return -1;
        }

        var maxBytes = name.Length * MaxUtf8BytesPerChar;
        if (maxBytes > ushort.MaxValue)
        {
            return -1;
        }

        if (_nameChunks.Count == 0 || _namePosition + maxBytes > FileIndexLayout.NameChunkSize)
        {
            if (_nameChunks.Count >= FileIndexLayout.MaxNameChunks)
            {
                return -1;
            }

            if (_nameChunks.Count > 0)
            {
                _nameChunkLengths.Add(_namePosition);
            }

            _nameChunks.Add(new byte[FileIndexLayout.NameChunkSize]);
            _namePosition = 0;
        }

        var status = Utf8.FromUtf16(name, _nameChunks[^1].AsSpan(_namePosition), out _, out var written, replaceInvalidSequences: false);
        if (status != OperationStatus.Done)
        {
            return -1;
        }

        if ((Count & FileIndexLayout.EntryChunkMask) == 0)
        {
            _entryChunks.Add(new FileIndexEntry[FileIndexLayout.EntryChunkSize]);
        }

        _entryChunks[^1][Count & FileIndexLayout.EntryChunkMask] = new FileIndexEntry
        {
            Size = size,
            Parent = parent,
            NameOffset = ((_nameChunks.Count - 1) << FileIndexLayout.NameChunkShift) | _namePosition,
            Modified = modified,
            NameLength = (ushort)written,
            Flags = flags,
        };
        _namePosition += written;
        return Count++;
    }

    // Kao u Everything-u: folderi (i koreni) pre fajlova, pa po imenu.
    private int CompareIds(int x, int y)
    {
        ref readonly var left = ref GetEntry(x);
        ref readonly var right = ref GetEntry(y);
        var isLeftFolder = left.Flags != FileIndexFlags.None;
        var isRightFolder = right.Flags != FileIndexFlags.None;
        if (isLeftFolder != isRightFolder)
        {
            return isLeftFolder ? -1 : 1;
        }

        var result = NameOrder.Compare(GetNameBytes(left), GetNameBytes(right));
        return result != 0 ? result : x.CompareTo(y);
    }

    private ref readonly FileIndexEntry GetEntry(int id) =>
        ref _entryChunks[id >> FileIndexLayout.EntryChunkShift][id & FileIndexLayout.EntryChunkMask];

    private ReadOnlySpan<byte> GetNameBytes(in FileIndexEntry entry) =>
        _nameChunks[entry.NameOffset >> FileIndexLayout.NameChunkShift]
            .AsSpan(entry.NameOffset & FileIndexLayout.NameChunkMask, entry.NameLength);

    private static int[] Merge(int[] left, int[] right, Comparison<int> comparison)
    {
        if (left.Length == 0)
        {
            return right;
        }

        var merged = new int[left.Length + right.Length];
        int i = 0, j = 0, k = 0;
        while (i < left.Length && j < right.Length)
        {
            merged[k++] = comparison(left[i], right[j]) <= 0 ? left[i++] : right[j++];
        }

        while (i < left.Length)
        {
            merged[k++] = left[i++];
        }

        while (j < right.Length)
        {
            merged[k++] = right[j++];
        }

        return merged;
    }

    /// <summary>Da li je ime koren diska ("C:").</summary>
    internal static bool IsDriveName(ReadOnlySpan<char> name) => name.Length == 2 && name[1] == DriveSeparator;
}
