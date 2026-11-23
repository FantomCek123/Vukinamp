using VukinamP.Sources.FileSearch;
using VukinamP.Sources.FileSearch.Index;
using VukinamP.Sources.FileSearch.Matching;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources.FileSearch;

/// <summary>Sopstveni indeks: gradnja, redosled po imenu, pretraga, redosledi, čitanje diskova i čuvanje u fajl.</summary>
public sealed class FileIndexTests : IDisposable
{
    private static readonly DateTimeOffset Old = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset New = new(2025, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Builder_KeepsNamesPathsAndAttributes()
    {
        var builder = new FileIndexBuilder();
        var root = builder.AddRoot(@"C:\");
        var music = builder.Add(root, "Muzika", isFolder: true, size: 0, Old);
        var song = builder.Add(music, "Đorđe - Ratnik.mp3", isFolder: false, size: 4_000_000, New);
        var index = builder.Publish(DateTime.UtcNow, isComplete: true);

        Assert.Equal(3, index.Count);
        Assert.Equal("C:", index.GetName(root));
        Assert.Equal(@"C:\Muzika\Đorđe - Ratnik.mp3", index.GetFullPath(song));
        Assert.True(index.IsFolder(music));
        Assert.False(index.IsFolder(song));

        var item = index.CreateItem(song);
        Assert.Equal("Đorđe - Ratnik.mp3", item.Name);
        Assert.Equal(@"C:\Muzika", item.DirectoryPath);
        Assert.Equal(@"C:\Muzika\Đorđe - Ratnik.mp3", item.FullPath);
        Assert.Equal(4_000_000, item.Size);
        Assert.Equal(New.UtcDateTime, item.ModifiedUtc);

        var drive = index.CreateItem(root);
        Assert.True(drive.IsDrive);
        Assert.True(drive.IsFolder);
        Assert.Equal(@"C:\", drive.FullPath);
        Assert.Null(drive.Size);

        var folder = index.CreateItem(music);
        Assert.Equal("C:", folder.DirectoryPath);
        Assert.Equal(@"C:\Muzika", folder.FullPath);
        Assert.Null(folder.Size);
    }

    [Fact]
    public void Builder_SkipsNamesThatAreNotValidUtf16()
    {
        var builder = new FileIndexBuilder();
        var root = builder.AddRoot(@"C:\");

        Assert.Equal(-1, builder.Add(root, "bad\uD800name.mp3", isFolder: false, size: 1, Old));
        Assert.Equal(1, builder.Count);
    }

    [Fact]
    public void ByName_FoldersFirst_ThenIgnoringCase_ThenOrdinal()
    {
        var index = Build(
            ("b.mp3", false), ("A.mp3", false), ("a.mp3", false), ("Zeta", true), ("ćao.mp3", false), ("cao.mp3", false), ("_x.mp3", false));

        var names = SearchNames(index, string.Empty, FileSearchFilter.Everything);

        Assert.Equal(["C:", "Zeta", "_x.mp3", "A.mp3", "a.mp3", "b.mp3", "cao.mp3", "ćao.mp3"], names);
    }

    [Fact]
    public void ProgressivePublish_MergesNewEntriesIntoSortedOrder()
    {
        var builder = new FileIndexBuilder();
        var root = builder.AddRoot(@"C:\");
        builder.Add(root, "m.mp3", isFolder: false, size: 1, Old);
        builder.Add(root, "c.mp3", isFolder: false, size: 1, Old);
        var first = builder.Publish(DateTime.UtcNow, isComplete: false);
        builder.Add(root, "a.mp3", isFolder: false, size: 1, Old);
        builder.Add(root, "z.mp3", isFolder: false, size: 1, Old);
        builder.Add(root, "d.mp3", isFolder: false, size: 1, Old);
        var second = builder.Publish(DateTime.UtcNow, isComplete: true);

        Assert.Equal(["c.mp3", "m.mp3"], SearchNames(first, "*.mp3", FileSearchFilter.Everything));
        Assert.Equal(["a.mp3", "c.mp3", "d.mp3", "m.mp3", "z.mp3"], SearchNames(second, "*.mp3", FileSearchFilter.Everything));
        Assert.False(first.IsComplete);
        Assert.True(second.IsComplete);
    }

    [Fact]
    public void ManyEntries_SearchAcrossPartitions_KeepsNameOrder()
    {
        var builder = new FileIndexBuilder();
        var root = builder.AddRoot(@"C:\");
        for (var i = 0; i < 70_000; i++)
        {
            builder.Add(root, $"track {69_999 - i:D5}.{(i % 3 == 0 ? "mp3" : "txt")}", isFolder: false, size: i, Old);
        }

        var index = builder.Publish(DateTime.UtcNow, isComplete: true);
        var ids = Search(index, string.Empty, FileSearchFilter.Audio, FileSearchSort.Default);
        var names = ids.Select(index.GetName).ToList();

        Assert.Equal(23_334, ids.Length);
        Assert.Equal(names.Order(StringComparer.OrdinalIgnoreCase), names);
    }

    [Fact]
    public void Sort_BySizeDatePathAndDescending()
    {
        var builder = new FileIndexBuilder();
        var root = builder.AddRoot(@"C:\");
        var b = builder.Add(root, "B", isFolder: true, size: 0, Old);
        var a = builder.Add(root, "A", isFolder: true, size: 0, Old);
        builder.Add(b, "small.mp3", isFolder: false, size: 10, New);
        builder.Add(a, "big.mp3", isFolder: false, size: 900, Old);
        builder.Add(a, "mid.mp3", isFolder: false, size: 500, Old.AddDays(1));
        builder.Add(b, "same.mp3", isFolder: false, size: 500, Old.AddDays(2));
        var index = builder.Publish(DateTime.UtcNow, isComplete: true);

        string[] Names(FileSearchSortColumn column, bool descending) =>
            [.. Search(index, string.Empty, FileSearchFilter.Audio, new FileSearchSort(column, descending)).Select(index.GetName)];

        Assert.Equal(["big.mp3", "mid.mp3", "same.mp3", "small.mp3"], Names(FileSearchSortColumn.Name, descending: false));
        Assert.Equal(["small.mp3", "same.mp3", "mid.mp3", "big.mp3"], Names(FileSearchSortColumn.Name, descending: true));
        Assert.Equal(["small.mp3", "mid.mp3", "same.mp3", "big.mp3"], Names(FileSearchSortColumn.Size, descending: false));
        Assert.Equal(["big.mp3", "same.mp3", "mid.mp3", "small.mp3"], Names(FileSearchSortColumn.Size, descending: true));
        Assert.Equal(["big.mp3", "mid.mp3", "same.mp3", "small.mp3"], Names(FileSearchSortColumn.DateModified, descending: false));
        Assert.Equal(["small.mp3", "same.mp3", "mid.mp3", "big.mp3"], Names(FileSearchSortColumn.DateModified, descending: true));
        Assert.Equal(["big.mp3", "mid.mp3", "same.mp3", "small.mp3"], Names(FileSearchSortColumn.Path, descending: false));
    }

    [Fact]
    public void Search_CanBeCancelled()
    {
        var index = Build(("a.mp3", false));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var query = new FileSearchQuery("a", FileSearchFilter.Everything, default, FileSearchSort.Default);
        Assert.True(CompiledSearch.TryCompile(query, out var search, out _));

        Assert.ThrowsAny<OperationCanceledException>(() => index.Search(search, query.Sort, cancelled.Token));
    }

    [Fact]
    public void Scanner_ReadsFoldersRecursively_WithSizesAndDates()
    {
        var album = Directory.CreateDirectory(_directory.Combine("Muzika", "Album")).FullName;
        var hidden = _directory.Combine("Muzika", "skriven.mp3");
        File.WriteAllBytes(Path.Combine(album, "01 Intro.mp3"), new byte[1500]);
        File.WriteAllBytes(Path.Combine(album, "cover.jpg"), new byte[10]);
        File.WriteAllBytes(hidden, new byte[3]);
        File.SetAttributes(hidden, FileAttributes.Hidden);
        File.SetLastWriteTimeUtc(Path.Combine(album, "01 Intro.mp3"), New.UtcDateTime);

        var builder = new FileIndexBuilder();
        var progress = 0;
        FileIndexScanner.Scan([_directory.Path], builder, () => progress++, CancellationToken.None);
        var index = builder.Publish(DateTime.UtcNow, isComplete: true);

        var audio = Search(index, string.Empty, FileSearchFilter.Audio, FileSearchSort.Default).Select(index.CreateItem).ToList();
        Assert.Equal(["01 Intro.mp3", "skriven.mp3"], audio.Select(item => item.Name));
        Assert.Equal(Path.Combine(album, "01 Intro.mp3"), audio[0].FullPath);
        Assert.Equal(1500, audio[0].Size);
        Assert.Equal(New.UtcDateTime, audio[0].ModifiedUtc);
        Assert.Equal(
            ["Album", "Muzika"],
            SearchNames(index, string.Empty, FileSearchFilter.Folder).Where(name => !name.Contains('\\', StringComparison.Ordinal)));
        Assert.Equal(0, progress);
    }

    [Fact]
    public void Scanner_MissingRoot_LeavesEmptyRoot()
    {
        var builder = new FileIndexBuilder();

        FileIndexScanner.Scan([_directory.Combine("nema")], builder, onProgress: null, CancellationToken.None);

        Assert.Equal(1, builder.Count);
    }

    [Fact]
    public void Scanner_StopsWhenCancelled()
    {
        Directory.CreateDirectory(_directory.Combine("a", "b"));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() =>
            FileIndexScanner.Scan([_directory.Path], new FileIndexBuilder(), onProgress: null, cancelled.Token));
    }

    [Fact]
    public void Store_RoundTrip_KeepsEverything()
    {
        var index = Build(("Đorđe.mp3", false), ("Album", true), ("b.flac", false));
        var file = _directory.Combine("data", "search-index.bin");

        FileIndexStore.Save(index, file);
        var loaded = FileIndexStore.TryLoad(file, out var problem);

        Assert.Null(problem);
        Assert.NotNull(loaded);
        Assert.Equal(index.Count, loaded.Count);
        Assert.Equal(index.CreatedUtc, loaded.CreatedUtc);
        Assert.True(loaded.IsComplete);
        Assert.Equal(SearchNames(index, string.Empty, FileSearchFilter.Everything), SearchNames(loaded, string.Empty, FileSearchFilter.Everything));
        Assert.Equal(index.CreateItem(1), loaded.CreateItem(1));
        Assert.False(File.Exists(file + ".tmp"));
    }

    [Fact]
    public void Store_MissingFile_IsNullWithoutProblem()
    {
        Assert.Null(FileIndexStore.TryLoad(_directory.Combine("nema.bin"), out var problem));
        Assert.Null(problem);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(40)]
    public void Store_DamagedFile_IsRejected(int cutAt)
    {
        var file = _directory.Combine("search-index.bin");
        FileIndexStore.Save(Build(("a.mp3", false), ("b.mp3", false)), file);
        var bytes = File.ReadAllBytes(file);
        File.WriteAllBytes(file, bytes[..Math.Min(cutAt, bytes.Length - 1)]);

        Assert.Null(FileIndexStore.TryLoad(file, out var problem));
        Assert.NotNull(problem);
    }

    [Fact]
    public void Store_CorruptParent_IsRejected()
    {
        var file = _directory.Combine("search-index.bin");
        FileIndexStore.Save(Build(("a.mp3", false)), file);
        var bytes = File.ReadAllBytes(file);

        // Stavke idu posle zaglavlja (32 bajta), dužine jedinog bloka imena (4) i imena "C:" i "a.mp3" (7 bajtova);
        // roditelj korena (bajtovi 8–11 stavke) postaje 5.
        const int entriesStart = 32 + 4 + 7;
        BitConverter.GetBytes(5).CopyTo(bytes, entriesStart + 8);
        File.WriteAllBytes(file, bytes);

        Assert.Null(FileIndexStore.TryLoad(file, out var problem));
        Assert.Contains("roditelj", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Store_OtherVersion_IsRejected()
    {
        var file = _directory.Combine("search-index.bin");
        FileIndexStore.Save(Build(("a.mp3", false)), file);
        var bytes = File.ReadAllBytes(file);
        BitConverter.GetBytes(FileIndexStore.FormatVersion + 1).CopyTo(bytes, 8);
        File.WriteAllBytes(file, bytes);

        Assert.Null(FileIndexStore.TryLoad(file, out var problem));
        Assert.Contains("verzija", problem, StringComparison.Ordinal);
    }

    private static FileIndex Build(params (string Name, bool IsFolder)[] entries)
    {
        var builder = new FileIndexBuilder();
        var root = builder.AddRoot(@"C:\");
        foreach (var (name, isFolder) in entries)
        {
            builder.Add(root, name, isFolder, size: 1, Old);
        }

        return builder.Publish(new DateTime(2026, 11, 13, 10, 0, 0, DateTimeKind.Utc), isComplete: true);
    }

    private static int[] Search(FileIndex index, string text, FileSearchFilter filter, FileSearchSort sort)
    {
        var query = new FileSearchQuery(text, filter, default, sort);
        Assert.True(CompiledSearch.TryCompile(query, out var search, out var error), error);
        return index.Search(search, sort);
    }

    private static List<string> SearchNames(FileIndex index, string text, FileSearchFilter filter) =>
        [.. Search(index, text, filter, FileSearchSort.Default).Select(index.GetName)];
}
