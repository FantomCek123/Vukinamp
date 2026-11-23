using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Sources.FileSearch;
using VukinamP.Sources.FileSearch.Everything;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources.FileSearch;

/// <summary>Izbor izvora: Everything kad radi (i dozvoljen je), inače sopstveni indeks; prelaz kad Everything ne odgovori.</summary>
public sealed class FileSearchServiceTests : IDisposable
{
    private static readonly FileSearchQuery AllAudio = new(string.Empty, FileSearchFilter.Audio, default, FileSearchSort.Default);

    private readonly TempDirectory _directory = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 13, 20, 0, 0, TimeSpan.Zero));
    private readonly FakeEverything _everything = new();
    private readonly LocalFileSearch _local;
    private bool _useEverything = true;

    public FileSearchServiceTests()
    {
        var root = _directory.Combine("music");
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root, "local.mp3"), [1]);
        _local = new LocalFileSearch(new LocalFileSearchOptions { GetRoots = () => [root] }, _time);
    }

    public void Dispose()
    {
        _local.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task EverythingReady_AnswersQueries_AndLocalIndexIsNotLoaded()
    {
        var service = CreateService();

        service.Activate();
        var page = await service.SearchAsync(AllAudio, 0, 10, CancellationToken.None);

        Assert.Equal(["everything.mp3"], page.Items.Select(item => item.Name));
        Assert.Equal(FileSearchBackend.Everything, service.GetStatus().Backend);
        Assert.False(_local.IsLoaded);
    }

    [Fact]
    public async Task EverythingUnavailable_UsesLocalIndex()
    {
        _everything.State = EverythingState.Unavailable;
        var service = CreateService();

        service.Activate();
        WaitUntil(() => _local.IsLoaded && _local.Phase == LocalIndexPhase.Idle);
        var page = await service.SearchAsync(AllAudio, 0, 10, CancellationToken.None);

        Assert.Equal(["local.mp3"], page.Items.Select(item => item.Name));
        // Koren (folder "music") i jedna pesma.
        Assert.Equal(new FileSearchStatus(FileSearchBackend.BuiltInIndex, FileSearchState.Ready, 2, service.GetStatus().Version), service.GetStatus());
    }

    [Fact]
    public async Task SettingOff_UsesLocalIndexEvenWhenEverythingRuns()
    {
        _useEverything = false;
        var service = CreateService();

        service.Activate();
        WaitUntil(() => _local.IsLoaded && _local.Phase == LocalIndexPhase.Idle);

        Assert.Equal(["local.mp3"], (await service.SearchAsync(AllAudio, 0, 10, CancellationToken.None)).Items.Select(item => item.Name));
        Assert.Equal(0, _everything.Searches);
    }

    [Fact]
    public async Task EverythingLoading_GivesEmptyPage_AndLoadingStatus()
    {
        _everything.State = EverythingState.Loading;
        var service = CreateService();

        var page = await service.SearchAsync(AllAudio, 0, 10, CancellationToken.None);

        Assert.Equal(0, page.TotalCount);
        Assert.Equal(FileSearchState.Loading, service.GetStatus().State);
        Assert.Equal(0, _everything.Searches);
    }

    [Fact]
    public async Task EverythingFailure_FallsBackToLocalIndex_ForHalfAMinute()
    {
        var service = CreateService();
        service.Activate();
        _everything.Fail = true;

        await service.SearchAsync(AllAudio, 0, 10, CancellationToken.None);
        Assert.Equal(FileSearchBackend.BuiltInIndex, service.GetStatus().Backend);
        WaitUntil(() => _local.IsLoaded && _local.Phase == LocalIndexPhase.Idle);

        _everything.Fail = false;
        Assert.Equal(["local.mp3"], (await service.SearchAsync(AllAudio, 0, 10, CancellationToken.None)).Items.Select(item => item.Name));

        _time.Advance(TimeSpan.FromSeconds(31));
        Assert.Equal(["everything.mp3"], (await service.SearchAsync(AllAudio, 0, 10, CancellationToken.None)).Items.Select(item => item.Name));
    }

    [Fact]
    public void Version_Changes_WhenEverythingFinishesLoading_OrOnRefresh()
    {
        _everything.State = EverythingState.Loading;
        var service = CreateService();

        var loading = service.GetStatus().Version;
        _everything.State = EverythingState.Ready;
        var ready = service.GetStatus().Version;
        Assert.NotEqual(loading, ready);
        Assert.Equal(ready, service.GetStatus().Version);

        service.Refresh(TimeSpan.FromMinutes(1));
        Assert.NotEqual(ready, service.GetStatus().Version);
    }

    [Fact]
    public void Deactivate_StartsUnloadOfLocalIndex()
    {
        _everything.State = EverythingState.Unavailable;
        var service = CreateService();
        service.Activate();
        WaitUntil(() => _local.IsLoaded && _local.Phase == LocalIndexPhase.Idle);

        service.Deactivate();
        _time.Advance(TimeSpan.FromMinutes(3));

        Assert.False(_local.IsLoaded);
    }

    private static void WaitUntil(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed > TimeSpan.FromSeconds(20))
            {
                throw new TimeoutException("Uslov nije ispunjen na vreme.");
            }

            Thread.Sleep(10);
        }
    }

    private FileSearchService CreateService() => new(_everything, _local, () => _useEverything, _time);

    private sealed class FakeEverything : IEverythingSearch
    {
        public EverythingState State { get; set; } = EverythingState.Ready;

        public bool Fail { get; set; }

        public int Searches { get; private set; }

        public EverythingState GetState() => State;

        public Task<FileSearchPage> SearchAsync(FileSearchQuery query, int offset, int count, CancellationToken cancellationToken)
        {
            Searches++;
            if (Fail)
            {
                throw new FileSearchUnavailableException("Lažni Everything ne odgovara.");
            }

            FileSearchItem[] items = [new("everything.mp3", @"C:\Muzika", IsFolder: false, IsDrive: false, 1, null)];
            return Task.FromResult(new FileSearchPage(query, items.Length, offset, items));
        }
    }
}
