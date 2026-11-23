using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Sources.Processes;
using VukinamP.Sources.Tools;
using VukinamP.Sources.YtDlp;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources;

/// <summary>
/// Pokretanje yt-dlp-a sa lažnim procesima: argumenti, ponavljanje posle prolazne greške, ažuriranje posle greške
/// zastarelog yt-dlp-a (jednom, uz jedan ponovni pokušaj), redovno ažuriranje najviše jednom dnevno, trajne greške bez
/// ponavljanja, najviše dva procesa istovremeno i ažuriranje koje čeka da procesi završe.
/// </summary>
public sealed class YtDlpRunnerTests : IDisposable
{
    private const string UpdateArgument = "-U";
    private const string Url = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ShortWait = TimeSpan.FromMilliseconds(100);
    private static readonly YtDlpOptions Options = new() { TransientRetryDelay = TimeSpan.Zero };

    private static readonly ProcessRunResult Forbidden = Failure("ERROR: unable to download video data: HTTP Error 403: Forbidden");
    private static readonly ProcessRunResult Offline = Failure("ERROR: [youtube] x: Unable to download webpage: <urlopen error [Errno 11001] getaddrinfo failed>");

    private readonly TempDirectory _directory = new();
    private readonly FakeProcessRunner _runner = new();
    private readonly FakeFileDownloader _downloader = new();
    private readonly ConcurrentQueue<ProcessRunResult> _results = new();
    private readonly string _toolsDirectory;
    private readonly FakeTimeProvider _time;
    private readonly ExternalToolManager _manager;
    private readonly YtDlpRunner _ytDlp;

    private Func<ProcessRunResult> _updateResult = () => new ProcessRunResult(0, "yt-dlp is up to date (stable@2025.12.08 from yt-dlp/yt-dlp)", string.Empty);

    public YtDlpRunnerTests()
    {
        _toolsDirectory = _directory.Combine("tools");
        Directory.CreateDirectory(_toolsDirectory);
        File.WriteAllText(YtDlpPath, "2025.12.08");
        File.WriteAllText(DenoPath, "deno 2.5.6 (stable, release, x86_64-pc-windows-msvc)");

        // Program je upravo "preuzet", pa redovno ažuriranje nije na redu dok test to ne promeni.
        _time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        _manager = new ExternalToolManager(_toolsDirectory, _runner, _downloader);
        _ytDlp = new YtDlpRunner(_manager, _runner, Options, _time);
        _runner.Handler = (request, _) => Task.FromResult(request.Arguments.Contains(UpdateArgument)
            ? _updateResult()
            : _results.TryDequeue(out var result) ? result : Success("{}"));
    }

    private string YtDlpPath => Path.Combine(_toolsDirectory, ExternalTools.YtDlp.FileName);

    private string DenoPath => Path.Combine(_toolsDirectory, ExternalTools.Deno.FileName);

    private string StampPath => Path.Combine(_toolsDirectory, YtDlpRunner.UpdateStampFileName);

    private int UpdateCount => _runner.Count(r => r.Arguments.Contains(UpdateArgument));

    private int RunCount => _runner.Count(r => !FakeProcessRunner.IsVersionCheck(r) && !r.Arguments.Contains(UpdateArgument));

    public void Dispose()
    {
        _ytDlp.Dispose();
        _manager.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task Run_Success_ReturnsOutput_WithToolArguments()
    {
        _results.Enqueue(Success("{\"id\":\"dQw4w9WgXcQ\"}"));

        var output = await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);

        Assert.Equal("{\"id\":\"dQw4w9WgXcQ\"}", output);
        var request = _runner.Requests.Single(r => r.Arguments.Contains(Url));
        Assert.Equal(YtDlpPath, request.FileName);
        Assert.Equal(
            ["--ignore-config", "--cache-dir", Path.Combine(_toolsDirectory, YtDlpRunner.CacheFolderName), "--js-runtimes", "deno:" + DenoPath, "-J", Url],
            request.Arguments);
        Assert.Equal(RunTimeout, request.Timeout);
        Assert.Equal(_toolsDirectory, request.WorkingDirectory);
        Assert.Equal("1", request.Environment["PYTHONUTF8"]);
        Assert.Equal(Path.Combine(_toolsDirectory, YtDlpRunner.DenoCacheFolderName), request.Environment["DENO_DIR"]);
        Assert.Equal(0, UpdateCount);
    }

    [Fact]
    public async Task Run_Outdated_UpdatesOnceAndRetries()
    {
        _results.Enqueue(Forbidden);
        _results.Enqueue(Success("ok"));

        var output = await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);

        Assert.Equal("ok", output);
        Assert.Equal(1, UpdateCount);
        Assert.Equal(2, RunCount);
        Assert.True(File.Exists(StampPath));
        Assert.Equal(_time.GetUtcNow(), YtDlpUpdateStamp.Read(StampPath, YtDlpPath)!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Run_OutdatedAfterUpdate_ThrowsOutdated()
    {
        _results.Enqueue(Forbidden);
        _results.Enqueue(Forbidden);

        var exception = await Assert.ThrowsAsync<YtDlpException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));

        Assert.Equal(YtDlpErrorKind.Outdated, exception.Kind);
        Assert.Equal(1, UpdateCount);
        Assert.Equal(2, RunCount);
    }

    [Fact]
    public async Task Run_OutdatedAndUpdateFails_ThrowsWithoutRetry()
    {
        _results.Enqueue(Forbidden);
        _updateResult = () => new ProcessRunResult(1, string.Empty, "ERROR: Unable to write to yt-dlp.exe; run as administrator");

        var exception = await Assert.ThrowsAsync<YtDlpException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));

        Assert.Equal(YtDlpErrorKind.Outdated, exception.Kind);
        Assert.Equal(1, RunCount);
        Assert.False(File.Exists(StampPath));
    }

    [Fact]
    public async Task Run_RepeatedOutdated_UpdatesOnlyOnceWithinCooldown()
    {
        _runner.Handler = (request, _) => Task.FromResult(request.Arguments.Contains(UpdateArgument) ? _updateResult() : Forbidden);

        await Assert.ThrowsAsync<YtDlpException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));
        await Assert.ThrowsAsync<YtDlpException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));

        Assert.Equal(1, UpdateCount);
        Assert.Equal(3, RunCount);

        _time.Advance(YtDlpOptions.DefaultForcedUpdateCooldown);
        await Assert.ThrowsAsync<YtDlpException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));
        Assert.Equal(2, UpdateCount);
    }

    [Fact]
    public async Task Run_TransientThenSuccess_Retries()
    {
        _results.Enqueue(Offline);
        _results.Enqueue(Success("ok"));

        var output = await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);

        Assert.Equal("ok", output);
        Assert.Equal(2, RunCount);
        Assert.Equal(0, UpdateCount);
    }

    [Fact]
    public async Task Run_TransientEveryTime_RetriesTwiceThenThrows()
    {
        _runner.Handler = (request, _) => Task.FromResult(Offline);

        var exception = await Assert.ThrowsAsync<YtDlpException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));

        Assert.Equal(YtDlpErrorKind.Transient, exception.Kind);
        Assert.Equal(1 + YtDlpOptions.DefaultTransientRetryCount, RunCount);
    }

    [Fact]
    public async Task Run_TimedOut_IsRetriedAsTransient()
    {
        _results.Enqueue(new ProcessRunResult(ProcessRunResult.KilledExitCode, string.Empty, string.Empty, TimedOut: true));
        _results.Enqueue(Success("ok"));

        Assert.Equal("ok", await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));
        Assert.Equal(2, RunCount);
    }

    [Fact]
    public async Task Run_TransientRetry_WaitsForDelay()
    {
        using var ytDlp = new YtDlpRunner(_manager, _runner, new YtDlpOptions { TransientRetryDelay = TimeSpan.FromSeconds(2) }, _time);
        _results.Enqueue(Offline);
        _results.Enqueue(Success("ok"));

        var run = ytDlp.RunAsync(["-J", Url], RunTimeout);
        await WaitUntilAsync(() => RunCount == 1);
        await Task.Delay(ShortWait);
        Assert.False(run.IsCompleted);

        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal("ok", await run.WaitAsync(Timeout));
    }

    [Theory]
    [InlineData("ERROR: [youtube] x: Video unavailable. This video has been removed by the uploader", YtDlpErrorKind.Unavailable)]
    [InlineData("ERROR: [youtube] x: Sign in to confirm you’re not a bot. Use --cookies-from-browser", YtDlpErrorKind.BotCheck)]
    [InlineData("ERROR: something strange", YtDlpErrorKind.Unknown)]
    public async Task Run_PermanentErrors_AreNotRetried(string standardError, YtDlpErrorKind kind)
    {
        _results.Enqueue(Failure(standardError));

        var exception = await Assert.ThrowsAsync<YtDlpException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));

        Assert.Equal(kind, exception.Kind);
        Assert.Equal(1, RunCount);
        Assert.Equal(0, UpdateCount);
    }

    [Fact]
    public async Task Run_ToolsCannotBeInstalled_ThrowsToolUnavailable()
    {
        File.Delete(YtDlpPath);
        File.Delete(DenoPath);

        var exception = await Assert.ThrowsAsync<YtDlpException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));

        Assert.Equal(YtDlpErrorKind.ToolUnavailable, exception.Kind);
        Assert.IsType<ToolInstallException>(exception.InnerException);
    }

    [Fact]
    public async Task Run_ProgramCannotStart_ThrowsToolUnavailable()
    {
        _runner.Handler = (request, _) => throw new ProcessStartException("Blokirao antivirus.");

        var exception = await Assert.ThrowsAsync<YtDlpException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout));

        Assert.Equal(YtDlpErrorKind.ToolUnavailable, exception.Kind);
    }

    [Fact]
    public async Task ScheduledUpdate_RunsWhenDue_OnlyOnce()
    {
        File.SetLastWriteTimeUtc(YtDlpPath, _time.GetUtcNow().UtcDateTime - TimeSpan.FromDays(2));

        await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);
        await _ytDlp.WhenUpdateIdleAsync().WaitAsync(Timeout);
        await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);
        await _ytDlp.WhenUpdateIdleAsync().WaitAsync(Timeout);

        Assert.Equal(1, UpdateCount);
        Assert.True(File.Exists(StampPath));

        _time.Advance(YtDlpOptions.DefaultUpdateInterval);
        await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);
        await _ytDlp.WhenUpdateIdleAsync().WaitAsync(Timeout);
        Assert.Equal(2, UpdateCount);
    }

    [Fact]
    public async Task ScheduledUpdate_StampIsRecent_DoesNotRun()
    {
        File.SetLastWriteTimeUtc(YtDlpPath, _time.GetUtcNow().UtcDateTime - TimeSpan.FromDays(30));
        YtDlpUpdateStamp.Write(StampPath, _time.GetUtcNow() - TimeSpan.FromHours(1));

        await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);
        await _ytDlp.WhenUpdateIdleAsync().WaitAsync(Timeout);

        Assert.Equal(0, UpdateCount);
    }

    [Fact]
    public async Task ScheduledUpdate_Failed_RetriesOnlyAfterInterval()
    {
        File.SetLastWriteTimeUtc(YtDlpPath, _time.GetUtcNow().UtcDateTime - TimeSpan.FromDays(2));
        _updateResult = () => new ProcessRunResult(1, string.Empty, "ERROR: Unable to download webpage: timed out");

        await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);
        await _ytDlp.WhenUpdateIdleAsync().WaitAsync(Timeout);
        await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);
        await _ytDlp.WhenUpdateIdleAsync().WaitAsync(Timeout);
        Assert.Equal(1, UpdateCount);
        Assert.False(File.Exists(StampPath));

        _time.Advance(YtDlpOptions.DefaultFailedUpdateRetryInterval);
        await _ytDlp.RunAsync(["-J", Url], RunTimeout).WaitAsync(Timeout);
        await _ytDlp.WhenUpdateIdleAsync().WaitAsync(Timeout);
        Assert.Equal(2, UpdateCount);
    }

    [Fact]
    public async Task Update_RestartExitCode_CountsAsSuccess()
    {
        _updateResult = () => new ProcessRunResult(YtDlpRunner.UpdatedRestartExitCode, "Updated yt-dlp to stable@2025.12.08", string.Empty);

        Assert.True(await _ytDlp.UpdateAsync(forced: false).WaitAsync(Timeout));
        Assert.True(File.Exists(StampPath));
    }

    [Fact]
    public async Task Run_AtMostTwoProcessesAtOnce()
    {
        var release = new TaskCompletionSource<ProcessRunResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = 0;
        var maxRunning = 0;
        _runner.Handler = async (request, _) =>
        {
            var now = Interlocked.Increment(ref running);
            InterlockedMax(ref maxRunning, now);
            try
            {
                return await release.Task;
            }
            finally
            {
                Interlocked.Decrement(ref running);
            }
        };

        var runs = Enumerable.Range(0, 4).Select(_ => _ytDlp.RunAsync(["-J", Url], RunTimeout)).ToList();
        await WaitUntilAsync(() => Volatile.Read(ref running) == YtDlpOptions.DefaultConcurrentProcesses);
        await Task.Delay(ShortWait);
        Assert.Equal(YtDlpOptions.DefaultConcurrentProcesses, Volatile.Read(ref running));

        release.SetResult(Success("ok"));
        await Task.WhenAll(runs).WaitAsync(Timeout);
        Assert.Equal(YtDlpOptions.DefaultConcurrentProcesses, maxRunning);
    }

    [Fact]
    public async Task Update_WaitsForRunningProcesses()
    {
        var release = new TaskCompletionSource<ProcessRunResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _runner.Handler = (request, _) => request.Arguments.Contains(UpdateArgument)
            ? Task.FromResult(_updateResult())
            : release.Task;

        var run = _ytDlp.RunAsync(["-J", Url], RunTimeout);
        await WaitUntilAsync(() => RunCount == 1);

        var update = _ytDlp.UpdateAsync(forced: true);
        await Task.Delay(ShortWait);
        Assert.Equal(0, UpdateCount);

        release.SetResult(Success("ok"));
        await run.WaitAsync(Timeout);
        Assert.True(await update.WaitAsync(Timeout));
        Assert.Equal(1, UpdateCount);
    }

    [Fact]
    public async Task Run_Cancelled_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _ytDlp.RunAsync(["-J", Url], RunTimeout, cancellation.Token).WaitAsync(Timeout));
    }

    [Fact]
    public async Task Run_InvalidTimeout_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _ytDlp.RunAsync(["-J", Url], TimeSpan.Zero));
    }

    [Fact]
    public void Options_OutOfRange_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new YtDlpOptions { ConcurrentProcesses = 3 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new YtDlpOptions { ConcurrentProcesses = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new YtDlpOptions { TransientRetryCount = 3 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new YtDlpOptions { UpdateInterval = TimeSpan.Zero });
    }

    [Fact]
    public void Stamp_MissingOrInvalid_FallsBackToProgramTime()
    {
        var programTime = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(YtDlpPath, programTime);

        Assert.Equal(new DateTimeOffset(programTime), YtDlpUpdateStamp.Read(StampPath, YtDlpPath));

        File.WriteAllText(StampPath, "not a date");
        Assert.Equal(new DateTimeOffset(programTime), YtDlpUpdateStamp.Read(StampPath, YtDlpPath));

        var later = new DateTimeOffset(2025, 7, 1, 0, 0, 0, TimeSpan.Zero);
        YtDlpUpdateStamp.Write(StampPath, later);
        Assert.Equal(later, YtDlpUpdateStamp.Read(StampPath, YtDlpPath));

        File.Delete(YtDlpPath);
        File.Delete(StampPath);
        Assert.Null(YtDlpUpdateStamp.Read(StampPath, YtDlpPath));
    }

    private static ProcessRunResult Success(string output) => new(0, output, string.Empty);

    private static ProcessRunResult Failure(string standardError) => new(1, string.Empty, standardError);

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while ((current = Volatile.Read(ref target)) < value && Interlocked.CompareExchange(ref target, value, current) != current)
        {
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Uslov nije ispunjen na vreme.");
            await Task.Delay(10);
        }
    }
}
