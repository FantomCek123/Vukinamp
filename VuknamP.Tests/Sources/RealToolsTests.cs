using VuknamP.Sources.Processes;
using VuknamP.Sources.Tools;
using VuknamP.Sources.YtDlp;
using VuknamP.Tests.Infrastructure;

namespace VuknamP.Tests.Sources;

/// <summary>
/// Pravo preuzimanje yt-dlp-a i Deno-a sa GitHub-a (oko 65 MB), provera sume, verzije i ažuriranja. Radi samo uz
/// promenljivu okruženja <c>VUKNAMP_NETWORK_TESTS=1</c> (ručna provera adresa i formata kontrolnih suma); inače se
/// odmah završava.
/// </summary>
public sealed class RealToolsTests
{
    private const string EnableVariable = "VUKNAMP_NETWORK_TESTS";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(20);

    [Fact]
    public async Task DownloadsVerifiesAndRunsRealTools()
    {
        if (Environment.GetEnvironmentVariable(EnableVariable) != "1")
        {
            return;
        }

        using var directory = new TempDirectory();
        using var downloader = new HttpFileDownloader();
        var runner = new ProcessRunner();
        using var manager = new ExternalToolManager(directory.Combine("tools"), runner, downloader);
        using var ytDlp = new YtDlpRunner(manager, runner);

        var ytDlpPath = await manager.EnsureInstalledAsync(ExternalTools.YtDlp).WaitAsync(Timeout);
        var denoPath = await manager.EnsureInstalledAsync(ExternalTools.Deno).WaitAsync(Timeout);

        Assert.True(await manager.GetVersionAsync(ExternalTools.YtDlp, ytDlpPath) >= ExternalTools.YtDlpMinimumVersion);
        Assert.True(await manager.GetVersionAsync(ExternalTools.Deno, denoPath) >= ExternalTools.DenoMinimumVersion);

        var output = await ytDlp.RunAsync(["--version"], TimeSpan.FromMinutes(1)).WaitAsync(Timeout);
        Assert.NotNull(ToolVersionParser.Parse(output));

        Assert.True(await ytDlp.UpdateAsync(forced: false).WaitAsync(Timeout));
    }
}
