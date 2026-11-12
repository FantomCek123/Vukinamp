using VuknamP.Audio.Decoding;
using VuknamP.Sources.Processes;
using VuknamP.Sources.Tools;
using VuknamP.Sources.YouTube;
using VuknamP.Sources.YtDlp;
using VuknamP.Tests.Infrastructure;

namespace VuknamP.Tests.Sources;

/// <summary>
/// Pravo preuzimanje yt-dlp-a i Deno-a sa GitHub-a (oko 65 MB), provera sume, verzije i ažuriranja, pa pravi uvoz i
/// skidanje jednog kratkog javnog YouTube videa (prvi video na YouTube-u, 19 s) i otvaranje skinutog fajla. Radi samo
/// uz promenljivu okruženja <c>VUKNAMP_NETWORK_TESTS=1</c> (ručna provera); inače se odmah završava.
/// </summary>
public sealed class RealToolsTests
{
    private const string EnableVariable = "VUKNAMP_NETWORK_TESTS";
    private const string ShortVideoUrl = "https://www.youtube.com/watch?v=jNQXAC9IVRw";

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(20);

    [Fact]
    public async Task DownloadsVerifiesAndRunsRealTools_ThenPlaysYouTubeVideoFromCache()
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

        var importer = new YouTubeTrackImporter(ytDlp, () => YouTubePlaylistLinkMode.WholePlaylist);
        var imported = await importer.ImportAsync(ShortVideoUrl).WaitAsync(Timeout);
        Assert.Empty(imported.Issues);
        var track = Assert.Single(imported.Tracks);
        Assert.False(string.IsNullOrWhiteSpace(track.Title));
        Assert.NotNull(track.Duration);

        var cache = new YouTubeAudioCache(directory.Combine("cache"));
        using var resolver = new YouTubeMediaResolver(ytDlp, cache, () => long.MaxValue);
        var media = await resolver.ResolveAsync(track.Location).WaitAsync(Timeout);

        Assert.True(new FileInfo(media.FilePath).Length > 0);
        using var stream = AudioFileOpener.Open(media.FilePath);
        Assert.True(stream.TotalTime > TimeSpan.FromSeconds(10));
    }
}
