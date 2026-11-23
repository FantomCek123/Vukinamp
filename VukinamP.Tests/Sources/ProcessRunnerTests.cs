using System.Diagnostics;
using VukinamP.Sources.Processes;

namespace VukinamP.Tests.Sources;

/// <summary>Pravo pokretanje procesa (cmd.exe): izlazni kod, oba toka, okruženje, istek vremena, prekid i veliki izlaz.</summary>
public sealed class ProcessRunnerTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Fact]
    public async Task Run_ReturnsExitCodeAndBothStreams()
    {
        var runner = new ProcessRunner();

        var result = await runner.RunAsync(new ProcessRunRequest(Cmd, ["/c", "echo out& echo err 1>&2& exit /b 3"])).WaitAsync(Timeout);

        Assert.Equal(3, result.ExitCode);
        Assert.False(result.TimedOut);
        Assert.False(result.Succeeded);
        Assert.Equal("out", result.StandardOutput.Trim());
        Assert.Equal("err", result.StandardError.Trim());
    }

    [Fact]
    public async Task Run_PassesEnvironmentAndWorkingDirectory()
    {
        var runner = new ProcessRunner();
        var workingDirectory = Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar);
        var request = new ProcessRunRequest(Cmd, ["/c", "echo %VUKINAMP_TEST_VALUE%& cd"])
        {
            Environment = new Dictionary<string, string> { ["VUKINAMP_TEST_VALUE"] = "vrednost" },
            WorkingDirectory = workingDirectory,
        };

        var result = await runner.RunAsync(request).WaitAsync(Timeout);

        var lines = result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.True(result.Succeeded);
        Assert.Equal("vrednost", lines[0]);
        Assert.Equal(Path.GetFullPath(workingDirectory), Path.GetFullPath(lines[1]), ignoreCase: true);
    }

    [Fact]
    public async Task Run_LargeOutput_DoesNotBlock()
    {
        const int LineCount = 5000;
        var runner = new ProcessRunner();

        var result = await runner.RunAsync(new ProcessRunRequest(Cmd, ["/c", $"for /L %i in (1,1,{LineCount}) do @(echo line %i& echo error %i 1>&2)"])).WaitAsync(Timeout);

        Assert.True(result.Succeeded);
        Assert.Equal(LineCount, result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Equal(LineCount, result.StandardError.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task Run_Timeout_KillsProcessTreeAndReportsTimedOut()
    {
        var runner = new ProcessRunner();
        var request = new ProcessRunRequest(Cmd, ["/c", "echo started& ping -n 30 127.0.0.1 >nul"]) { Timeout = TimeSpan.FromMilliseconds(500) };
        var stopwatch = Stopwatch.StartNew();

        var result = await runner.RunAsync(request).WaitAsync(Timeout);

        Assert.True(result.TimedOut);
        Assert.False(result.Succeeded);
        Assert.Equal(ProcessRunResult.KilledExitCode, result.ExitCode);
        Assert.Equal("started", result.StandardOutput.Trim());
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(15), $"Trajalo {stopwatch.Elapsed}.");
    }

    [Fact]
    public async Task Run_Cancelled_KillsProcessAndThrows()
    {
        var runner = new ProcessRunner();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var stopwatch = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => runner.RunAsync(new ProcessRunRequest(Cmd, ["/c", "ping -n 30 127.0.0.1 >nul"]), cancellation.Token).WaitAsync(Timeout));

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(15), $"Trajalo {stopwatch.Elapsed}.");
    }

    [Fact]
    public async Task Run_MissingProgram_ThrowsProcessStartException()
    {
        var runner = new ProcessRunner();
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".exe");

        await Assert.ThrowsAsync<ProcessStartException>(() => runner.RunAsync(new ProcessRunRequest(missing, [])));
    }

    [Fact]
    public void Request_InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentException>(() => new ProcessRunRequest(" ", []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProcessRunRequest(Cmd, []) { Timeout = TimeSpan.Zero });
    }

    [Fact]
    public void Request_CopiesArguments()
    {
        var arguments = new List<string> { "a" };
        var request = new ProcessRunRequest(Cmd, arguments);

        arguments.Add("b");

        Assert.Equal(["a"], request.Arguments);
    }

    [Fact]
    public async Task Run_ReportsEachOutputLineAsItArrives()
    {
        var runner = new ProcessRunner();
        var lines = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var request = new ProcessRunRequest(Cmd, ["/c", "echo one& echo two& echo three"]) { StandardOutputLine = lines.Enqueue };

        var result = await runner.RunAsync(request).WaitAsync(Timeout);

        Assert.True(result.Succeeded);
        Assert.Equal(["one", "two", "three"], lines.Select(line => line.Trim()));
        Assert.Equal(3, result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }
}
