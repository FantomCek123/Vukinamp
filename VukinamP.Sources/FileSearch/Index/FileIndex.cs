using System.Buffers;
using System.Runtime.ExceptionServices;
using System.Text.Unicode;
using VukinamP.Sources.FileSearch.Matching;

namespace VukinamP.Sources.FileSearch.Index;

/// <summary>
/// Nepromenljiv snimak indeksa fajlova: stavke, imena i redosled po imenu. Pretraga ide redom po imenu, na više niti,
/// pa su rezultati odmah poređani po imenu; ostali redosledi se računaju iz njih.
/// </summary>
/// <remarks>
/// Snimak deli blokove sa graditeljem (<see cref="FileIndexBuilder"/>): graditelj posle objave samo dodaje iza
/// <see cref="Count"/>, a snimak nikad ne čita dalje od toga, pa je čitanje bezbedno sa bilo koje niti.
/// </remarks>
public sealed class FileIndex
{
    // Pretraga deli listu na delove za niti; prekid se proverava na svakih 4096 stavki.
    private const int PartitionSize = 16_384;
    private const int CancellationCheckMask = 4095;

    private const int DateShift = 31;
    private const int PathRankShift = 32;

    private readonly FileIndexEntry[][] _entries;
    private readonly byte[][] _names;
    private int[]? _folderRanks;

    internal FileIndex(
        FileIndexEntry[][] entries,
        byte[][] names,
        int[] nameChunkLengths,
        int count,
        int[] byName,
        DateTime createdUtc,
        bool isComplete)
    {
        _entries = entries;
        _names = names;
        NameChunkLengths = nameChunkLengths;
        Count = count;
        ByName = byName;
        CreatedUtc = createdUtc;
        IsComplete = isComplete;
    }

    /// <summary>Prazan indeks.</summary>
    public static FileIndex Empty { get; } = new([], [], [], 0, [], DateTime.MinValue, isComplete: true);

    /// <summary>Broj stavki (fajlova, foldera i korena).</summary>
    public int Count { get; }

    /// <summary>Kad je snimak napravljen (kraj čitanja diskova za potpun snimak).</summary>
    public DateTime CreatedUtc { get; }

    /// <summary>Da li je čitanje diskova završeno (inače je ovo međusnimak dok čitanje traje).</summary>
    public bool IsComplete { get; }

    internal int[] ByName { get; }

    internal FileIndexEntry[][] EntryChunks => _entries;

    internal byte[][] NameChunks => _names;

    internal int[] NameChunkLengths { get; }

    /// <summary>Da li je stavka folder (ili koren).</summary>
    public bool IsFolder(int id) => (GetEntry(id).Flags & (FileIndexFlags.Folder | FileIndexFlags.Root)) != 0;

    /// <summary>Ime stavke ("C:" za disk).</summary>
    public string GetName(int id)
    {
        Span<char> buffer = stackalloc char[MatchCandidate.MaxNameLength];
        return new string(buffer[..DecodeName(id, buffer)]);
    }

    /// <summary>Puna putanja stavke ("C:\Muzika\pesma.mp3"; za disk "C:"); prazno kad je preduga.</summary>
    public string GetFullPath(int id)
    {
        var buffer = ArrayPool<char>.Shared.Rent(MatchCandidate.MaxPathLength);
        try
        {
            var length = WriteFullPath(id, buffer.AsSpan(0, MatchCandidate.MaxPathLength));
            return length <= 0 ? string.Empty : new string(buffer, 0, length);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    /// <summary>Stavka kako je prikazuje lista rezultata.</summary>
    public FileSearchItem CreateItem(int id)
    {
        ref readonly var entry = ref GetEntry(id);
        var isRoot = (entry.Flags & FileIndexFlags.Root) != 0;
        var isFolder = isRoot || (entry.Flags & FileIndexFlags.Folder) != 0;
        var name = GetName(id);
        var directory = entry.Parent >= 0 ? GetFullPath(entry.Parent) : string.Empty;
        var isDrive = isRoot && FileIndexBuilder.IsDriveName(name);
        return new FileSearchItem(
            name,
            directory,
            isFolder,
            isDrive,
            isFolder ? null : entry.Size,
            entry.Modified == 0 ? null : DateTime.UnixEpoch.AddSeconds(entry.Modified));
    }

    /// <summary>
    /// Stavke koje pretraga propušta, poređane po <paramref name="sort"/> (kod istih vrednosti po imenu).
    /// </summary>
    /// <exception cref="OperationCanceledException">Pretraga je prekinuta.</exception>
    /// <exception cref="System.Text.RegularExpressions.RegexMatchTimeoutException">Regularni izraz je prespor.</exception>
    public int[] Search(CompiledSearch search, FileSearchSort sort, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(search);

        var matches = search.MatchesEverything ? (int[])ByName.Clone() : Filter(search, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        Sort(matches, sort);
        return matches;
    }

    internal ref readonly FileIndexEntry GetEntry(int id)
    {
        if ((uint)id >= (uint)Count)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, "Stavka nije u indeksu.");
        }

        return ref _entries[id >> FileIndexLayout.EntryChunkShift][id & FileIndexLayout.EntryChunkMask];
    }

    internal ReadOnlySpan<byte> GetNameBytes(int id)
    {
        ref readonly var entry = ref GetEntry(id);
        return _names[entry.NameOffset >> FileIndexLayout.NameChunkShift]
            .AsSpan(entry.NameOffset & FileIndexLayout.NameChunkMask, entry.NameLength);
    }

    /// <summary>Ime u <paramref name="destination"/>; vraća broj znakova.</summary>
    internal int DecodeName(int id, Span<char> destination)
    {
        Utf8.ToUtf16(GetNameBytes(id), destination, out _, out var written);
        return written;
    }

    /// <summary>Puna putanja u <paramref name="destination"/>; vraća dužinu, ili −1 kad ne staje.</summary>
    internal int WriteFullPath(int id, Span<char> destination)
    {
        Span<char> name = stackalloc char[MatchCandidate.MaxNameLength];
        var position = destination.Length;
        var current = id;
        while (true)
        {
            var length = DecodeName(current, name);
            if (length > position)
            {
                return -1;
            }

            position -= length;
            name[..length].CopyTo(destination[position..]);

            var parent = GetEntry(current).Parent;
            if (parent < 0)
            {
                break;
            }

            if (position == 0)
            {
                return -1;
            }

            destination[--position] = FileIndexLayout.PathSeparator;
            current = parent;
        }

        var total = destination.Length - position;
        destination[position..].CopyTo(destination);
        return total;
    }

    private int[] Filter(CompiledSearch search, CancellationToken cancellationToken)
    {
        var order = ByName;
        var partitionCount = (order.Length + PartitionSize - 1) / PartitionSize;
        var parts = new int[partitionCount][];
        var options = new ParallelOptions { CancellationToken = cancellationToken };

        try
        {
            Parallel.For(
                0,
                partitionCount,
                options,
                search.CreateCandidate,
                (partition, _, candidate) =>
                {
                    var start = partition * PartitionSize;
                    var end = Math.Min(order.Length, start + PartitionSize);
                    var found = new List<int>();
                    for (var i = start; i < end; i++)
                    {
                        if ((i & CancellationCheckMask) == 0)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                        }

                        var id = order[i];
                        if (search.IsMatch(candidate, this, id))
                        {
                            found.Add(id);
                        }
                    }

                    parts[partition] = [.. found];
                    return candidate;
                },
                candidate => candidate.Dispose());
        }
        catch (AggregateException exception)
        {
            // Prva greška niti ide pozivaocu kakva jeste (prekid, prespor regularni izraz).
            ExceptionDispatchInfo.Throw(exception.Flatten().InnerExceptions[0]);
            throw;
        }

        var total = parts.Sum(part => part.Length);
        var matches = new int[total];
        var position = 0;
        foreach (var part in parts)
        {
            part.CopyTo(matches, position);
            position += part.Length;
        }

        return matches;
    }

    // Ulaz je poređan po imenu; drugi redosledi kod istih vrednosti zadržavaju redosled po imenu.
    private void Sort(int[] matches, FileSearchSort sort)
    {
        switch (sort.Column)
        {
            case FileSearchSortColumn.Path:
                var ranks = FolderRanks;
                SortByKey(matches, (id, position) =>
                {
                    var parent = GetEntry(id).Parent;
                    return ((long)(parent < 0 ? 0 : ranks[parent] + 1) << PathRankShift) | (uint)position;
                });
                break;
            case FileSearchSortColumn.DateModified:
                SortByKey(matches, (id, position) => ((long)GetEntry(id).Modified << DateShift) | (uint)position);
                break;
            case FileSearchSortColumn.Size:
                SortBySize(matches);
                break;
        }

        if (sort.Descending)
        {
            Array.Reverse(matches);
        }
    }

    private static void SortByKey(int[] matches, Func<int, int, long> getKey)
    {
        var keys = new long[matches.Length];
        for (var i = 0; i < matches.Length; i++)
        {
            keys[i] = getKey(matches[i], i);
        }

        Array.Sort(keys, matches);
    }

    // Veličina ne može da se spakuje sa redosledom u jedan broj, pa se jednake veličine posle vraćaju po imenu.
    private void SortBySize(int[] matches)
    {
        var sizes = new long[matches.Length];
        var positions = new int[matches.Length];
        for (var i = 0; i < matches.Length; i++)
        {
            ref readonly var entry = ref GetEntry(matches[i]);
            sizes[i] = IsFolder(matches[i]) ? -1 : entry.Size;
            positions[i] = i;
        }

        Array.Sort(sizes, positions);
        for (var start = 0; start < sizes.Length;)
        {
            var end = start + 1;
            while (end < sizes.Length && sizes[end] == sizes[start])
            {
                end++;
            }

            if (end - start > 1)
            {
                Array.Sort(positions, start, end - start);
            }

            start = end;
        }

        var original = (int[])matches.Clone();
        for (var i = 0; i < matches.Length; i++)
        {
            matches[i] = original[positions[i]];
        }
    }

    // Redni broj svakog foldera kad se folderi obiđu po putanji (deca po imenu): ključ za redosled po putanji.
    private int[] FolderRanks => LazyInitializer.EnsureInitialized(ref _folderRanks, ComputeFolderRanks);

    private int[] ComputeFolderRanks()
    {
        var count = Count;
        var virtualRoot = count;

        // Deca svakog foldera po imenu, u jednom nizu (početak po folderu), pa obilazak u dubinu sa stekom.
        var starts = new int[count + 2];
        foreach (var id in ByName)
        {
            if (IsFolder(id))
            {
                var parent = GetEntry(id).Parent;
                starts[(parent < 0 ? virtualRoot : parent) + 1]++;
            }
        }

        for (var i = 1; i < starts.Length; i++)
        {
            starts[i] += starts[i - 1];
        }

        var children = new int[starts[^1]];
        var fill = (int[])starts.Clone();
        foreach (var id in ByName)
        {
            if (IsFolder(id))
            {
                var parent = GetEntry(id).Parent;
                children[fill[parent < 0 ? virtualRoot : parent]++] = id;
            }
        }

        var ranks = new int[count];
        var stack = new Stack<int>();
        PushChildren(stack, children, starts, virtualRoot);
        var rank = 0;
        while (stack.Count > 0)
        {
            var folder = stack.Pop();
            ranks[folder] = rank++;
            PushChildren(stack, children, starts, folder);
        }

        return ranks;
    }

    private static void PushChildren(Stack<int> stack, int[] children, int[] starts, int folder)
    {
        for (var i = starts[folder + 1] - 1; i >= starts[folder]; i--)
        {
            stack.Push(children[i]);
        }
    }
}
