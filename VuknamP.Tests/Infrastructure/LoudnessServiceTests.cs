using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using VuknamP.Core.Loudness;
using VuknamP.Core.Media;
using VuknamP.Infrastructure.Loudness;

namespace VuknamP.Tests.Infrastructure;

/// <summary>Keš glasnoće: jedno merenje po fajlu, deljenje i prekid merenja, čuvanje na disku i granica veličine.</summary>
public sealed class LoudnessServiceTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(5);

    private readonly TempDirectory _directory = new();
    private readonly FakeTimeProvider _time = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task GetLoudness_MeasuresOnceThenAnswersFromCache()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer);
        var media = CreateFile("a.mp3");
        analyzer.Results[media.FilePath] = new TrackLoudness(-12.5, 0.9);

        var first = await service.GetLoudnessAsync(media).WaitAsync(Timeout);
        var second = await service.GetLoudnessAsync(media).WaitAsync(Timeout);

        Assert.Equal(new TrackLoudness(-12.5, 0.9), first);
        Assert.Equal(first, second);
        Assert.Single(analyzer.Calls);
        Assert.Equal(1, service.Count);
        Assert.Equal(0, service.PendingCount);
    }

    [Fact]
    public async Task Prefetch_MeasuresInBackground_ThenRequestIsAnsweredFromCache()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer);
        var first = CreateFile("a.mp3");
        var second = CreateFile("b.mp3");

        service.Prefetch([first.FilePath, second.FilePath, first.FilePath, _directory.Combine("nema.mp3")]);
        await WaitUntilAsync(() => service.Count == 2 && service.BackgroundCount == 0);

        Assert.Equal(FakeLoudnessAnalyzer.DefaultResult, await service.GetLoudnessAsync(second).WaitAsync(Timeout));
        Assert.Equal([first.FilePath, second.FilePath], analyzer.Calls);

        // Već izmereni se ne šalju ponovo.
        service.Prefetch([first.FilePath]);
        Assert.Equal(0, service.BackgroundCount);
    }

    [Fact]
    public async Task Prefetch_RealRequestInterruptsBackgroundMeasurement_AndGoesFirst()
    {
        using var analyzer = new FakeLoudnessAnalyzer { Gate = new ManualResetEventSlim() };
        await using var service = CreateService(analyzer);
        var background = CreateFile("pozadina.mp3");
        var wanted = CreateFile("trazena.mp3");

        service.Prefetch([background.FilePath]);
        Assert.True(await analyzer.Started.WaitAsync(Timeout));

        // Pravi zahtev prekida merenje unapred; pozadinski fajl se meri posle njega.
        var request = service.GetLoudnessAsync(wanted);
        Assert.True(await analyzer.Started.WaitAsync(Timeout));
        analyzer.Gate!.Set();

        Assert.Equal(FakeLoudnessAnalyzer.DefaultResult, await request.WaitAsync(Timeout));
        await WaitUntilAsync(() => service.Count == 2);
        Assert.Equal([background.FilePath, wanted.FilePath, background.FilePath], analyzer.Calls);
    }

    [Fact]
    public async Task GetLoudness_PathDiffersOnlyInCase_IsSameFile()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer);
        var media = CreateFile("Song.mp3");

        await service.GetLoudnessAsync(media).WaitAsync(Timeout);
        await service.GetLoudnessAsync(new PlayableMedia(media.FilePath.ToUpperInvariant())).WaitAsync(Timeout);

        Assert.Single(analyzer.Calls);
    }

    [Fact]
    public async Task GetLoudness_ConcurrentRequests_ShareOneMeasurement()
    {
        using var analyzer = new FakeLoudnessAnalyzer { Gate = new ManualResetEventSlim() };
        await using var service = CreateService(analyzer);
        var media = CreateFile("a.mp3");

        var first = service.GetLoudnessAsync(media);
        var second = service.GetLoudnessAsync(media);
        Assert.True(await analyzer.Started.WaitAsync(Timeout));
        analyzer.Gate!.Set();

        Assert.Equal(FakeLoudnessAnalyzer.DefaultResult, await first.WaitAsync(Timeout));
        Assert.Equal(FakeLoudnessAnalyzer.DefaultResult, await second.WaitAsync(Timeout));
        Assert.Single(analyzer.Calls);
    }

    [Fact]
    public async Task GetLoudness_ChangedFile_IsMeasuredAgain()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer);
        var media = CreateFile("a.mp3");
        await service.GetLoudnessAsync(media).WaitAsync(Timeout);

        await File.AppendAllTextAsync(media.FilePath, "više podataka");
        analyzer.Results[media.FilePath] = new TrackLoudness(-8, 1);
        var loudness = await service.GetLoudnessAsync(media).WaitAsync(Timeout);

        Assert.Equal(new TrackLoudness(-8, 1), loudness);
        Assert.Equal(2, analyzer.Calls.Count);
        Assert.Equal(1, service.Count);
    }

    [Fact]
    public async Task GetLoudness_MissingFile_IsNullWithoutMeasuring()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer);

        var loudness = await service.GetLoudnessAsync(new PlayableMedia(_directory.Combine("missing.mp3"))).WaitAsync(Timeout);

        Assert.Null(loudness);
        Assert.Empty(analyzer.Calls);
    }

    [Fact]
    public async Task GetLoudness_FailedMeasurement_IsNullAndNotCached()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer);
        var media = CreateFile("broken.mp3");
        analyzer.FailingPaths[media.FilePath] = true;

        Assert.Null(await service.GetLoudnessAsync(media).WaitAsync(Timeout));
        Assert.Null(await service.GetLoudnessAsync(media).WaitAsync(Timeout));

        Assert.Equal(2, analyzer.Calls.Count);
        Assert.Equal(0, service.Count);
    }

    [Fact]
    public async Task GetLoudness_NotMeasurableResult_IsCachedToo()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer);
        var media = CreateFile("silence.wav");
        analyzer.Results[media.FilePath] = new TrackLoudness(null, 0);

        await service.GetLoudnessAsync(media).WaitAsync(Timeout);
        var loudness = await service.GetLoudnessAsync(media).WaitAsync(Timeout);

        Assert.False(loudness!.IsMeasurable);
        Assert.Single(analyzer.Calls);
    }

    [Fact]
    public async Task GetLoudness_LastWaiterCancelled_StopsMeasurement()
    {
        using var analyzer = new FakeLoudnessAnalyzer { Gate = new ManualResetEventSlim() };
        await using var service = CreateService(analyzer);
        var media = CreateFile("a.mp3");
        using var cancellation = new CancellationTokenSource();

        var request = service.GetLoudnessAsync(media, cancellation.Token);
        Assert.True(await analyzer.Started.WaitAsync(Timeout));
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request.WaitAsync(Timeout));
        Assert.True(analyzer.LastToken.IsCancellationRequested);
        Assert.Equal(0, service.PendingCount);

        // Fajl se meri ponovo kad zatreba.
        analyzer.Gate!.Set();
        Assert.Equal(FakeLoudnessAnalyzer.DefaultResult, await service.GetLoudnessAsync(media).WaitAsync(Timeout));
        Assert.Equal(2, analyzer.Calls.Count);
    }

    [Fact]
    public async Task GetLoudness_QueuedRequestCancelled_IsNeverMeasured()
    {
        using var analyzer = new FakeLoudnessAnalyzer { Gate = new ManualResetEventSlim() };
        await using var service = CreateService(analyzer);
        var first = CreateFile("a.mp3");
        var second = CreateFile("b.mp3");
        using var cancellation = new CancellationTokenSource();

        var running = service.GetLoudnessAsync(first);
        Assert.True(await analyzer.Started.WaitAsync(Timeout));
        var queued = service.GetLoudnessAsync(second, cancellation.Token);
        await WaitUntilAsync(() => service.PendingCount == 2);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued.WaitAsync(Timeout));

        analyzer.Gate!.Set();
        await running.WaitAsync(Timeout);
        await WaitUntilAsync(() => service.PendingCount == 0);

        Assert.Equal([first.FilePath], analyzer.Calls);
    }

    [Fact]
    public async Task GetLoudness_OneOfTwoWaitersCancelled_MeasurementContinues()
    {
        using var analyzer = new FakeLoudnessAnalyzer { Gate = new ManualResetEventSlim() };
        await using var service = CreateService(analyzer);
        var media = CreateFile("a.mp3");
        using var cancellation = new CancellationTokenSource();

        var cancelled = service.GetLoudnessAsync(media, cancellation.Token);
        var kept = service.GetLoudnessAsync(media);
        Assert.True(await analyzer.Started.WaitAsync(Timeout));
        await WaitUntilAsync(() => service.WaiterCount == 2);
        Assert.Equal(1, service.PendingCount);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.WaitAsync(Timeout));
        Assert.False(analyzer.LastToken.IsCancellationRequested);

        analyzer.Gate!.Set();

        Assert.Equal(FakeLoudnessAnalyzer.DefaultResult, await kept.WaitAsync(Timeout));
    }

    [Fact]
    public async Task Cache_IsSavedAfterDelay_AndLoadedByNextRun()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        var media = CreateFile("a.mp3");
        analyzer.Results[media.FilePath] = new TrackLoudness(-15.25, 0.75);
        var cacheFile = _directory.Combine("loudness.json");

        await using (var service = CreateService(analyzer, cacheFile))
        {
            await service.GetLoudnessAsync(media).WaitAsync(Timeout);
            Assert.False(File.Exists(cacheFile));

            _time.Advance(SaveDelay);
            await WaitUntilAsync(() => File.Exists(cacheFile));
        }

        using var nextAnalyzer = new FakeLoudnessAnalyzer();
        await using var next = CreateService(nextAnalyzer, cacheFile);
        Assert.Equal(1, await next.LoadAsync());

        var loudness = await next.GetLoudnessAsync(media).WaitAsync(Timeout);

        Assert.Equal(new TrackLoudness(-15.25, 0.75), loudness);
        Assert.Empty(nextAnalyzer.Calls);
    }

    [Fact]
    public async Task DisposeAsync_SavesPendingChanges()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        var media = CreateFile("a.mp3");
        var cacheFile = _directory.Combine("loudness.json");

        await using (var service = CreateService(analyzer, cacheFile))
        {
            await service.GetLoudnessAsync(media).WaitAsync(Timeout);
        }

        Assert.True(File.Exists(cacheFile));
        var json = await File.ReadAllTextAsync(cacheFile);
        Assert.Contains("\"version\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"loudness\":-20", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DisposeAsync_CancelsRunningMeasurement()
    {
        using var analyzer = new FakeLoudnessAnalyzer { Gate = new ManualResetEventSlim() };
        var service = CreateService(analyzer);
        var request = service.GetLoudnessAsync(CreateFile("a.mp3"));
        Assert.True(await analyzer.Started.WaitAsync(Timeout));

        await service.DisposeAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request.WaitAsync(Timeout));
        Assert.True(analyzer.LastToken.IsCancellationRequested);
    }

    [Fact]
    public async Task Capacity_EvictsLeastRecentlyUsedFile()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer, maxEntries: 2);
        var a = CreateFile("a.mp3");
        var b = CreateFile("b.mp3");
        var c = CreateFile("c.mp3");

        await service.GetLoudnessAsync(a).WaitAsync(Timeout);
        _time.Advance(TimeSpan.FromMinutes(1));
        await service.GetLoudnessAsync(b).WaitAsync(Timeout);
        _time.Advance(TimeSpan.FromMinutes(1));
        await service.GetLoudnessAsync(a).WaitAsync(Timeout);
        _time.Advance(TimeSpan.FromMinutes(1));
        await service.GetLoudnessAsync(c).WaitAsync(Timeout);

        Assert.Equal(2, service.Count);
        Assert.Equal(3, analyzer.Calls.Count);

        await service.GetLoudnessAsync(a).WaitAsync(Timeout);
        Assert.Equal(3, analyzer.Calls.Count);

        await service.GetLoudnessAsync(b).WaitAsync(Timeout);
        Assert.Equal(4, analyzer.Calls.Count);
    }

    [Fact]
    public async Task Load_SkipsInvalidEntriesAndKeepsValidOnes()
    {
        var media = CreateFile("a.mp3");
        var info = new FileInfo(media.FilePath);
        var cacheFile = _directory.Combine("loudness.json");
        var modified = info.LastWriteTimeUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        var path = media.FilePath.Replace("\\", "\\\\", StringComparison.Ordinal);
        await File.WriteAllTextAsync(
            cacheFile,
            $$"""
            {
              // komentar i zarez na kraju se prihvataju
              "version": 2,
              "unknown": true,
              "entries": [
                { "path": "{{path}}", "size": {{info.Length}}, "modified": "{{modified}}", "loudness": -11.5, "peak": 0.5 },
                { "path": "relative.mp3", "size": 1, "loudness": -10, "peak": 0.5 },
                { "path": "C:\\x.mp3", "size": -1, "loudness": -10, "peak": 0.5 },
                { "path": "C:\\y.mp3", "size": 1, "loudness": -10, "peak": -0.5 },
                null,
              ],
            }
            """,
            Encoding.UTF8);

        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer, cacheFile);

        Assert.Equal(1, await service.LoadAsync());
        Assert.Equal(new TrackLoudness(-11.5, 0.5), await service.GetLoudnessAsync(media).WaitAsync(Timeout));
        Assert.Empty(analyzer.Calls);
    }

    [Fact]
    public async Task Load_CorruptMainFile_UsesBackup_ThenEmpty()
    {
        var cacheFile = _directory.Combine("loudness.json");
        var media = CreateFile("a.mp3");

        using (var analyzer = new FakeLoudnessAnalyzer())
        {
            await using var service = CreateService(analyzer, cacheFile);
            await service.GetLoudnessAsync(media).WaitAsync(Timeout);
            await service.SaveAsync();
            await service.GetLoudnessAsync(CreateFile("b.mp3")).WaitAsync(Timeout);
            await service.SaveAsync();
        }

        await File.WriteAllTextAsync(cacheFile, "{ oštećen");
        using (var analyzer = new FakeLoudnessAnalyzer())
        {
            await using var fromBackup = CreateService(analyzer, cacheFile);
            Assert.Equal(1, await fromBackup.LoadAsync());
        }

        await File.WriteAllTextAsync(cacheFile, "{ oštećen");
        await File.WriteAllTextAsync(cacheFile + ".bak", "[]");
        using (var analyzer = new FakeLoudnessAnalyzer())
        {
            await using var empty = CreateService(analyzer, cacheFile);
            Assert.Equal(0, await empty.LoadAsync());
        }
    }

    [Fact]
    public async Task Load_MoreEntriesThanCapacity_KeepsMostRecentlyUsed()
    {
        var cacheFile = _directory.Combine("loudness.json");
        var files = new[] { CreateFile("a.mp3"), CreateFile("b.mp3"), CreateFile("c.mp3") };

        using (var analyzer = new FakeLoudnessAnalyzer())
        {
            await using var service = CreateService(analyzer, cacheFile);
            foreach (var file in files)
            {
                await service.GetLoudnessAsync(file).WaitAsync(Timeout);
                _time.Advance(TimeSpan.FromMinutes(1));
            }
        }

        using var nextAnalyzer = new FakeLoudnessAnalyzer();
        await using var next = CreateService(nextAnalyzer, cacheFile, maxEntries: 2);
        Assert.Equal(2, await next.LoadAsync());

        await next.GetLoudnessAsync(files[2]).WaitAsync(Timeout);
        await next.GetLoudnessAsync(files[1]).WaitAsync(Timeout);
        Assert.Empty(nextAnalyzer.Calls);

        await next.GetLoudnessAsync(files[0]).WaitAsync(Timeout);
        Assert.Single(nextAnalyzer.Calls);
    }

    [Fact]
    public async Task GetLoudness_AlreadyCancelled_IsCancelled()
    {
        using var analyzer = new FakeLoudnessAnalyzer();
        await using var service = CreateService(analyzer);

        var request = service.GetLoudnessAsync(CreateFile("a.mp3"), new CancellationToken(canceled: true));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.Empty(analyzer.Calls);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(stopwatch.Elapsed < Timeout, "Uslov nije ispunjen na vreme.");
            await Task.Delay(1);
        }
    }

    private LoudnessService CreateService(FakeLoudnessAnalyzer analyzer, string? cacheFile = null, int maxEntries = LoudnessService.DefaultMaxEntries) =>
        new(analyzer, cacheFile ?? _directory.Combine("loudness.json"), _time, maxEntries: maxEntries, saveDelay: SaveDelay);

    private PlayableMedia CreateFile(string name)
    {
        var path = _directory.Combine(name);
        File.WriteAllText(path, name);
        return new PlayableMedia(path);
    }
}
