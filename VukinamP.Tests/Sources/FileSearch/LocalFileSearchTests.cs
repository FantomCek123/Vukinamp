using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Sources.FileSearch;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources.FileSearch;

/// <summary>Sopstvena pretraga u radu: učitavanje, čitanje diskova u pozadini, čuvanje, oslobađanje i osvežavanje.</summary>
public sealed class LocalFileSearchTests : IDisposable
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(20);
    private static readonly FileSearchQuery AllAudio = new(string.Empty, FileSearchFilter.Audio, default, FileSearchSort.Default);

    private readonly TempDirectory _directory = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 13, 20, 0, 0, TimeSpan.Zero));

    public LocalFileSearchTests()
    {
        Directory.CreateDirectory(MusicRoot);
        File.WriteAllBytes(Path.Combine(MusicRoot, "a.mp3"), [1]);
        File.WriteAllBytes(Path.Combine(MusicRoot, "b.flac"), [1, 2]);
        File.WriteAllBytes(Path.Combine(MusicRoot, "notes.txt"), [1]);
    }

    private string MusicRoot => _directory.Combine("music");

    private string IndexFile => _directory.Combine("data", "search-index.bin");

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task Activate_ReadsRoots_ThenSearchFindsFiles()
    {
        using var search = Create(indexFile: null);

        Assert.Equal(0, (await search.SearchAsync(AllAudio, 0, 10, CancellationToken.None)).TotalCount);
        ActivateAndWait(search);
        var page = await search.SearchAsync(AllAudio, 0, 10, CancellationToken.None);

        Assert.Equal(["a.mp3", "b.flac"], page.Items.Select(item => item.Name));
        Assert.Equal(Path.Combine(MusicRoot, "b.flac"), page.Items[1].FullPath);
        Assert.Equal(LocalIndexPhase.Idle, search.Phase);
        // Koren (folder "music") i tri fajla.
        Assert.Equal(4, search.Count);
    }

    [Fact]
    public async Task Search_ReturnsRequestedPage()
    {
        for (var i = 0; i < 20; i++)
        {
            File.WriteAllBytes(Path.Combine(MusicRoot, $"t{i:D2}.mp3"), [1]);
        }

        using var search = Create(indexFile: null);
        ActivateAndWait(search);
        var query = new FileSearchQuery("t", FileSearchFilter.Audio, default, FileSearchSort.Default);

        var page = await search.SearchAsync(query, 5, 3, CancellationToken.None);

        Assert.Equal(20, page.TotalCount);
        Assert.Equal(5, page.Offset);
        Assert.Equal(["t05.mp3", "t06.mp3", "t07.mp3"], page.Items.Select(item => item.Name));
        Assert.Empty((await search.SearchAsync(query, 25, 3, CancellationToken.None)).Items);
    }

    [Fact]
    public async Task InvalidRegex_GivesErrorPage()
    {
        using var search = Create(indexFile: null);
        ActivateAndWait(search);
        var query = new FileSearchQuery("([", FileSearchFilter.Everything, new FileSearchOptions(false, false, false, false, Regex: true), FileSearchSort.Default);

        var page = await search.SearchAsync(query, 0, 10, CancellationToken.None);

        Assert.Equal(0, page.TotalCount);
        Assert.NotNull(page.Error);
    }

    [Fact]
    public async Task FirstScan_IsSaved_AndNextStart_ShowsSavedIndexBeforeScanning()
    {
        using (var first = Create(IndexFile))
        {
            ActivateAndWait(first);
        }

        Assert.True(File.Exists(IndexFile));

        // Drugo pokretanje: čitanje diskova čeka, a rezultati su već tu iz sačuvanog indeksa.
        using var release = new ManualResetEventSlim();
        using var second = new LocalFileSearch(
            new LocalFileSearchOptions
            {
                IndexFile = IndexFile,
                GetRoots = () =>
                {
                    release.Wait(WaitTimeout);
                    return [MusicRoot];
                },
            },
            _time);
        second.Activate();
        WaitUntil(() => second.IsLoaded);

        var page = await second.SearchAsync(AllAudio, 0, 10, CancellationToken.None);
        Assert.Equal(["a.mp3", "b.flac"], page.Items.Select(item => item.Name));
        Assert.Equal(LocalIndexPhase.Scanning, second.Phase);

        release.Set();
        WaitUntil(() => second.Phase == LocalIndexPhase.Idle);
    }

    [Fact]
    public void Deactivate_UnloadsAfterDelay_AndSavesNewerIndex()
    {
        using var search = Create(IndexFile);
        ActivateAndWait(search);
        File.Delete(IndexFile);
        Rescan(search);

        search.Deactivate();
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.True(search.IsLoaded);

        var version = search.Version;
        _time.Advance(TimeSpan.FromMinutes(1));

        Assert.False(search.IsLoaded);
        Assert.NotEqual(version, search.Version);
        Assert.True(File.Exists(IndexFile));
    }

    [Fact]
    public void Reactivate_BeforeDelay_KeepsIndex()
    {
        using var search = Create(indexFile: null);
        ActivateAndWait(search);

        search.Deactivate();
        _time.Advance(TimeSpan.FromMinutes(1));
        search.Activate();
        _time.Advance(TimeSpan.FromMinutes(5));

        Assert.True(search.IsLoaded);
    }

    [Fact]
    public async Task Refresh_RescansOnlyWhenOlderThanMaxAge()
    {
        using var search = Create(indexFile: null);
        ActivateAndWait(search);
        File.WriteAllBytes(Path.Combine(MusicRoot, "c.wav"), [1]);

        var version = search.Version;
        search.Refresh(TimeSpan.FromHours(1));
        Thread.Sleep(200);
        Assert.Equal(version, search.Version);

        _time.Advance(TimeSpan.FromMinutes(2));
        search.Refresh(TimeSpan.FromMinutes(1));
        WaitUntil(() => search.Version != version && search.Phase == LocalIndexPhase.Idle);
        search.InvalidateResults();

        var page = await search.SearchAsync(AllAudio, 0, 10, CancellationToken.None);
        Assert.Equal(["a.mp3", "b.flac", "c.wav"], page.Items.Select(item => item.Name));
    }

    [Fact]
    public async Task SameQuery_KeepsResultsOfOldIndex_UntilInvalidated()
    {
        using var search = Create(indexFile: null);
        ActivateAndWait(search);
        Assert.Equal(2, (await search.SearchAsync(AllAudio, 0, 10, CancellationToken.None)).TotalCount);

        File.WriteAllBytes(Path.Combine(MusicRoot, "c.wav"), [1]);
        Rescan(search);

        Assert.Equal(2, (await search.SearchAsync(AllAudio, 0, 10, CancellationToken.None)).TotalCount);
        search.InvalidateResults();
        Assert.Equal(3, (await search.SearchAsync(AllAudio, 0, 10, CancellationToken.None)).TotalCount);
    }

    [Fact]
    public void Dispose_IsSafeTwice_AndStopsActivation()
    {
        var search = Create(indexFile: null);
        search.Dispose();
        search.Dispose();
        search.Activate();

        Assert.False(search.IsLoaded);
    }

    private static void WaitUntil(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed > WaitTimeout)
            {
                throw new TimeoutException("Uslov nije ispunjen na vreme.");
            }

            Thread.Sleep(10);
        }
    }

    private static void ActivateAndWait(LocalFileSearch search)
    {
        var version = search.Version;
        search.Activate();
        WaitUntil(() => search.Version != version && search.IsLoaded && search.Phase == LocalIndexPhase.Idle);
    }

    private void Rescan(LocalFileSearch search)
    {
        var version = search.Version;
        _time.Advance(TimeSpan.FromMinutes(5));
        search.Refresh(TimeSpan.Zero);
        WaitUntil(() => search.Version != version && search.Phase == LocalIndexPhase.Idle);
    }

    private LocalFileSearch Create(string? indexFile) =>
        new(new LocalFileSearchOptions { IndexFile = indexFile, GetRoots = () => [MusicRoot] }, _time);
}
