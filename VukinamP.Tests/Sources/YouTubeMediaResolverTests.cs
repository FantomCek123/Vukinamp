using Microsoft.Extensions.Time.Testing;
using VukinamP.Core.Media;
using VukinamP.Sources.Resolving;
using VukinamP.Sources.YouTube;
using VukinamP.Sources.YtDlp;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources;

/// <summary>
/// Puštanje YouTube pesama iz keša preko lažnog yt-dlp-a koji "skida" tako što upiše fajl: keš bez skidanja, argumenti,
/// deljenje i prekid skidanja, greške, poruka "nisi bot" i čišćenje keša posle skidanja.
/// </summary>
public sealed class YouTubeMediaResolverTests : IDisposable
{
    private const int AudioSize = 1000;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ShortWait = TimeSpan.FromMilliseconds(100);
    private static readonly YouTubeLocation Video = YouTubeLocation.FromVideoId("dQw4w9WgXcQ");
    private static readonly YouTubeLocation OtherVideo = YouTubeLocation.FromVideoId("aaaaaaaaaaa");

    private readonly TempDirectory _directory = new();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly FakeYtDlp _ytDlp = new();
    private readonly YouTubeAudioCache _cache;
    private long _limit = long.MaxValue;

    public YouTubeMediaResolverTests()
    {
        _cache = new YouTubeAudioCache(_directory.Combine("cache"), _time);
        Directory.CreateDirectory(_cache.Directory);
        _ytDlp.Handler = (arguments, _) => Download(arguments);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task Cached_ReturnsFileWithoutYtDlp()
    {
        using var resolver = CreateResolver();
        var path = _cache.GetPath(Video.VideoId);
        File.WriteAllBytes(path, new byte[AudioSize]);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow - TimeSpan.FromDays(3));

        var media = await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        Assert.Equal(path, media.FilePath);
        Assert.Empty(_ytDlp.Calls);
        Assert.True(File.GetLastWriteTimeUtc(path) > DateTime.UtcNow - TimeSpan.FromDays(1));
    }

    [Fact]
    public async Task NotCached_DownloadsBestM4aIntoCache()
    {
        using var resolver = CreateResolver();

        var media = await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        var path = _cache.GetPath(Video.VideoId);
        Assert.Equal(path, media.FilePath);
        Assert.True(File.Exists(path));
        var call = Assert.Single(_ytDlp.Calls);
        Assert.Equal(
            ["-f", "bestaudio[ext=m4a]", "--no-playlist", "--newline", "--progress-template", YtDlpProgress.Template, "--no-mtime", "-o", path, "--", Video.WatchUrl.AbsoluteUri],
            call.Arguments);
        Assert.Equal(YouTubeMediaResolver.DownloadTimeout, call.Timeout);

        // Drugi put iz keša.
        await resolver.ResolveAsync(Video).WaitAsync(Timeout);
        Assert.Single(_ytDlp.Calls);
    }

    [Fact]
    public async Task PercentInPath_IsEscapedForYtDlp()
    {
        var cache = new YouTubeAudioCache(_directory.Combine("100% cache"), _time);
        Directory.CreateDirectory(cache.Directory);
        using var resolver = new YouTubeMediaResolver(_ytDlp, cache, () => _limit, _time);

        var media = await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        var arguments = Assert.Single(_ytDlp.Calls).Arguments;
        Assert.Contains("100%% cache", arguments[arguments.ToList().IndexOf("-o") + 1], StringComparison.Ordinal);
        Assert.True(File.Exists(media.FilePath));
    }

    [Fact]
    public async Task ConcurrentRequests_ShareOneDownload()
    {
        var release = new TaskCompletionSource();
        _ytDlp.Handler = async (arguments, _) =>
        {
            await release.Task;
            return await Download(arguments);
        };
        using var resolver = CreateResolver();

        var first = resolver.ResolveAsync(Video);
        var second = resolver.ResolveAsync(Video);
        release.SetResult();

        Assert.Equal((await first.WaitAsync(Timeout)).FilePath, (await second.WaitAsync(Timeout)).FilePath);
        Assert.Single(_ytDlp.Calls);
    }

    [Fact]
    public async Task NobodyWaits_DownloadIsCancelled()
    {
        var cancelled = new TaskCompletionSource();
        _ytDlp.Handler = async (_, token) =>
        {
            using var registration = token.Register(() => cancelled.TrySetResult());
            await Task.Delay(System.Threading.Timeout.Infinite, token);
            return string.Empty;
        };
        using var resolver = CreateResolver();
        using var cancellation = new CancellationTokenSource();

        var request = resolver.ResolveAsync(Video, cancellation.Token);
        await WaitUntilAsync(() => !_ytDlp.Calls.IsEmpty);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request.WaitAsync(Timeout));
        await cancelled.Task.WaitAsync(Timeout);
        await WaitUntilAsync(() => resolver.ActiveDownloads == 0);
    }

    [Fact]
    public async Task OneOfTwoCancels_DownloadContinuesForTheOther()
    {
        var release = new TaskCompletionSource();
        _ytDlp.Handler = async (arguments, token) =>
        {
            await release.Task.WaitAsync(token);
            return await Download(arguments);
        };
        using var resolver = CreateResolver();
        using var cancellation = new CancellationTokenSource();

        var cancelledRequest = resolver.ResolveAsync(Video, cancellation.Token);
        var other = resolver.ResolveAsync(Video);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledRequest.WaitAsync(Timeout));

        release.SetResult();
        Assert.True(File.Exists((await other.WaitAsync(Timeout)).FilePath));
        Assert.Single(_ytDlp.Calls);
    }

    [Fact]
    public async Task AfterCancelledDownload_NewRequestDownloadsAgain()
    {
        var attempt = 0;
        _ytDlp.Handler = async (arguments, token) =>
        {
            if (Interlocked.Increment(ref attempt) == 1)
            {
                await Task.Delay(System.Threading.Timeout.Infinite, token);
            }

            return await Download(arguments);
        };
        using var resolver = CreateResolver();
        using var cancellation = new CancellationTokenSource();

        var first = resolver.ResolveAsync(Video, cancellation.Token);
        await WaitUntilAsync(() => !_ytDlp.Calls.IsEmpty);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.WaitAsync(Timeout));

        var media = await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        Assert.True(File.Exists(media.FilePath));
        Assert.Equal(2, _ytDlp.Calls.Count);
    }

    [Theory]
    [InlineData(YtDlpErrorKind.Unavailable, MediaOpenError.NotFound)]
    [InlineData(YtDlpErrorKind.Transient, MediaOpenError.Unavailable)]
    [InlineData(YtDlpErrorKind.ToolUnavailable, MediaOpenError.Unavailable)]
    [InlineData(YtDlpErrorKind.BotCheck, MediaOpenError.Unavailable)]
    public async Task Errors_BecomeMediaOpenException(YtDlpErrorKind kind, MediaOpenError error)
    {
        _ytDlp.Handler = (_, _) => throw new YtDlpException(kind, "yt-dlp: poruka");
        using var resolver = CreateResolver();

        var exception = await Assert.ThrowsAsync<MediaOpenException>(() => resolver.ResolveAsync(Video).WaitAsync(Timeout));

        Assert.Equal(error, exception.Error);
        Assert.IsType<YtDlpException>(exception.InnerException);
        Assert.Equal(0, resolver.ActiveDownloads);
    }

    [Fact]
    public async Task FinishedWithoutFile_IsUnreadable()
    {
        _ytDlp.Handler = (_, _) => Task.FromResult(string.Empty);
        using var resolver = CreateResolver();

        var exception = await Assert.ThrowsAsync<MediaOpenException>(() => resolver.ResolveAsync(Video).WaitAsync(Timeout));

        Assert.Equal(MediaOpenError.Unreadable, exception.Error);
    }

    [Fact]
    public async Task BotCheck_RaisesSignInRequired_AtMostOncePerInterval()
    {
        _ytDlp.Handler = (_, _) => throw new YtDlpException(YtDlpErrorKind.BotCheck, "yt-dlp: not a bot");
        using var resolver = CreateResolver();
        var raised = 0;
        resolver.SignInRequired += (_, _) => Interlocked.Increment(ref raised);

        await Assert.ThrowsAsync<MediaOpenException>(() => resolver.ResolveAsync(Video).WaitAsync(Timeout));
        await Assert.ThrowsAsync<MediaOpenException>(() => resolver.ResolveAsync(OtherVideo).WaitAsync(Timeout));
        Assert.Equal(1, raised);

        _time.Advance(YouTubeMediaResolver.SignInNoticeInterval);
        await Assert.ThrowsAsync<MediaOpenException>(() => resolver.ResolveAsync(Video).WaitAsync(Timeout));
        Assert.Equal(2, raised);
    }

    [Fact]
    public async Task AfterDownload_CacheIsTrimmed_KeepingNewTrack()
    {
        var old = _cache.GetPath("bbbbbbbbbbb");
        File.WriteAllBytes(old, new byte[AudioSize]);
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow - TimeSpan.FromDays(10));
        _limit = AudioSize;
        using var resolver = CreateResolver();

        var media = await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        Assert.True(File.Exists(media.FilePath));
        Assert.False(File.Exists(old));
    }

    [Fact]
    public async Task TrimCache_KeepsRecentlyResolvedTracks()
    {
        using var resolver = CreateResolver();
        var first = await resolver.ResolveAsync(Video).WaitAsync(Timeout);
        var second = await resolver.ResolveAsync(OtherVideo).WaitAsync(Timeout);
        _limit = 0;

        resolver.TrimCache();

        Assert.True(File.Exists(first.FilePath));
        Assert.True(File.Exists(second.FilePath));
    }

    [Fact]
    public async Task LocalFile_IsNotResolved_AndLeadTimeIsReported()
    {
        using var resolver = CreateResolver();
        var local = LocalFileLocation.FromPath(@"C:\Muzika\a.mp3");

        Assert.False(resolver.CanResolve(local));
        Assert.True(resolver.CanResolve(Video));
        await Assert.ThrowsAsync<ArgumentException>(() => resolver.ResolveAsync(local));

        var chain = new MediaResolverChain([LocalFileMediaResolver.Instance, resolver]);
        Assert.Equal(YouTubeMediaResolver.DownloadLeadTime, chain.PreparationLeadTime);
        Assert.Equal(TimeSpan.Zero, new MediaResolverChain([LocalFileMediaResolver.Instance]).PreparationLeadTime);
    }

    [Fact]
    public async Task CachedFileWithEditList_IsFixedBeforePlaying()
    {
        // Najmanji MP4 sa edit listom u traci: moov(trak(edts)).
        byte[] mp4 = [0, 0, 0, 24, .. "moov"u8, 0, 0, 0, 16, .. "trak"u8, 0, 0, 0, 8, .. "edts"u8];
        var path = _cache.GetPath(Video.VideoId);
        File.WriteAllBytes(path, mp4);
        using var resolver = CreateResolver();

        await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        Assert.Empty(Mp4EditListPatcher.FindEditBoxes(path));
        Assert.Empty(_ytDlp.Calls);
    }

    [Fact]
    public async Task FreshInfo_DownloadsWithoutNewQuery_ThenDeletesIt()
    {
        _cache.SaveInfo(Video.VideoId, "{\"id\":\"dQw4w9WgXcQ\"}");
        using var resolver = CreateResolver();

        await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        var arguments = Assert.Single(_ytDlp.Calls).Arguments;
        Assert.Equal(["--load-info-json", _cache.GetInfoPath(Video.VideoId)], arguments.TakeLast(2));
        Assert.DoesNotContain(Video.WatchUrl.AbsoluteUri, arguments);
        Assert.False(File.Exists(_cache.GetInfoPath(Video.VideoId)));
    }

    [Fact]
    public async Task StaleInfo_IsNotUsed()
    {
        _cache.SaveInfo(Video.VideoId, "{}");
        File.SetLastWriteTimeUtc(_cache.GetInfoPath(Video.VideoId), _time.GetUtcNow().UtcDateTime - YouTubeAudioCache.StalePartialAge);
        using var resolver = CreateResolver();

        await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        Assert.Equal(Video.WatchUrl.AbsoluteUri, Assert.Single(_ytDlp.Calls).Arguments[^1]);
    }

    [Fact]
    public async Task InfoDownloadFails_RetriesWithNewQuery()
    {
        _cache.SaveInfo(Video.VideoId, "{}");
        _ytDlp.Handler = (arguments, _) => arguments.Contains("--load-info-json")
            ? throw new YtDlpException(YtDlpErrorKind.Outdated, "yt-dlp: HTTP Error 403: Forbidden")
            : Download(arguments);
        using var resolver = CreateResolver();

        var media = await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        Assert.True(File.Exists(media.FilePath));
        Assert.Equal(2, _ytDlp.Calls.Count);
        Assert.Equal(Video.WatchUrl.AbsoluteUri, _ytDlp.Calls.Last().Arguments[^1]);
        Assert.False(File.Exists(_cache.GetInfoPath(Video.VideoId)));
    }

    [Fact]
    public async Task State_FollowsDownload()
    {
        var release = new TaskCompletionSource();
        _ytDlp.OutputLines = ["[download] Destination: x", YtDlpProgress.Marker + " 500 1000 NA"];
        _ytDlp.Handler = async (arguments, _) =>
        {
            await release.Task;
            return await Download(arguments);
        };
        using var resolver = CreateResolver();

        Assert.Equal(MediaDownloadPhase.NotDownloaded, resolver.GetState(Video).Phase);
        var before = resolver.Version;

        var request = resolver.ResolveAsync(Video);
        await WaitUntilAsync(() => resolver.GetState(Video).Phase == MediaDownloadPhase.Downloading);
        Assert.Equal(new MediaDownloadState(MediaDownloadPhase.Downloading, 0.5), resolver.GetState(Video));
        Assert.NotEqual(before, resolver.Version);

        release.SetResult();
        await request.WaitAsync(Timeout);
        Assert.Equal(MediaDownloadPhase.Downloaded, resolver.GetState(Video).Phase);
        Assert.Equal(MediaDownloadState.None, resolver.GetState(LocalFileLocation.FromPath(@"C:\Muzika\a.mp3")));
    }

    [Fact]
    public async Task State_BeforeProgress_IsConnecting()
    {
        var release = new TaskCompletionSource();
        _ytDlp.Handler = async (arguments, _) =>
        {
            await release.Task;
            return await Download(arguments);
        };
        using var resolver = CreateResolver();

        var request = resolver.ResolveAsync(Video);
        await WaitUntilAsync(() => !_ytDlp.Calls.IsEmpty);

        Assert.Equal(MediaDownloadPhase.Connecting, resolver.GetState(Video).Phase);
        release.SetResult();
        await request.WaitAsync(Timeout);
    }

    [Fact]
    public async Task Trim_MakesTrackNotDownloadedAgain()
    {
        using var resolver = CreateResolver();
        await resolver.ResolveAsync(Video).WaitAsync(Timeout);
        await resolver.ResolveAsync(OtherVideo).WaitAsync(Timeout);
        Assert.Equal(MediaDownloadPhase.Downloaded, resolver.GetState(Video).Phase);

        // Pet novih pesama potiskuje prve dve iz zaštite poslednjih.
        foreach (var id in new[] { "ccccccccccc", "ddddddddddd", "eeeeeeeeeee", "fffffffffff" })
        {
            await resolver.ResolveAsync(YouTubeLocation.FromVideoId(id)).WaitAsync(Timeout);
        }

        File.SetLastWriteTimeUtc(_cache.GetPath(Video.VideoId), DateTime.UtcNow - TimeSpan.FromDays(1));
        _limit = 5 * AudioSize;
        resolver.TrimCache();

        Assert.Equal(MediaDownloadPhase.NotDownloaded, resolver.GetState(Video).Phase);
    }

    [Fact]
    public async Task Prefetch_DownloadsWithoutWaiter_AndResolveJoins()
    {
        var release = new TaskCompletionSource();
        _ytDlp.Handler = async (arguments, token) =>
        {
            await release.Task.WaitAsync(token);
            return await Download(arguments);
        };
        using var resolver = CreateResolver();

        resolver.Prefetch(Video);
        await WaitUntilAsync(() => !_ytDlp.Calls.IsEmpty);

        // Zahtev koji odustane ne prekida skidanje započeto unapred.
        using (var cancellation = new CancellationTokenSource())
        {
            var abandoned = resolver.ResolveAsync(Video, cancellation.Token);
            await cancellation.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned.WaitAsync(Timeout));
        }

        var request = resolver.ResolveAsync(Video);
        release.SetResult();

        Assert.True(File.Exists((await request.WaitAsync(Timeout)).FilePath));
        Assert.Single(_ytDlp.Calls);
    }

    [Fact]
    public async Task Prefetch_CachedOrLocal_DoesNothing()
    {
        using var resolver = CreateResolver();
        await resolver.ResolveAsync(Video).WaitAsync(Timeout);

        resolver.Prefetch(Video);
        resolver.Prefetch(LocalFileLocation.FromPath(@"C:\Muzika\a.mp3"));

        Assert.Single(_ytDlp.Calls);
        Assert.Equal(0, resolver.ActiveDownloads);
    }

    [Fact]
    public async Task Prefetch_Failure_IsQuiet_AndRetriedOnResolve()
    {
        var attempt = 0;
        _ytDlp.Handler = (arguments, _) => Interlocked.Increment(ref attempt) == 1
            ? throw new YtDlpException(YtDlpErrorKind.Transient, "yt-dlp: timed out")
            : Download(arguments);
        using var resolver = CreateResolver();

        resolver.Prefetch(Video);
        await WaitUntilAsync(() => resolver.ActiveDownloads == 0 && !_ytDlp.Calls.IsEmpty);

        Assert.True(File.Exists((await resolver.ResolveAsync(Video).WaitAsync(Timeout)).FilePath));
        Assert.Equal(2, _ytDlp.Calls.Count);
    }

    private YouTubeMediaResolver CreateResolver() => new(_ytDlp, _cache, () => _limit, _time);

    private static async Task<string> Download(IReadOnlyList<string> arguments)
    {
        await File.WriteAllBytesAsync(FakeYtDlp.OutputPath(arguments), new byte[AudioSize]);
        return string.Empty;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Uslov nije ispunjen na vreme.");
            await Task.Delay(10);
        }

        await Task.Delay(ShortWait / 10);
    }
}
